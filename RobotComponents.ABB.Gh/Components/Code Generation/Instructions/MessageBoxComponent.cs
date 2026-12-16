// SPDX-License-Identifier: GPL-3.0-or-later
// This file is part of Robot Components (Modified)
// Original project: https://github.com/RobotComponents/RobotComponents
// Modified project: https://github.com/jpdrude/RobotComponents
//
// Copyright (c) 2026 EDEK Uni Kassel
//
// Author:
//   - Jan Philipp Drude (2026)
//
// For license details, see the LICENSE file in the project root.

// System Libs
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
// Grasshopper Libs
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using GH_IO.Serialization;
// RobotComponents
using RobotComponents.ABB.Actions;
using RobotComponents.ABB.Actions.Dynamic;
using RobotComponents.ABB.Enumerations;
using RobotComponents.ABB.Gh.Parameters.Actions;
using RobotComponents.ABB.Gh.Utils;

namespace RobotComponents.ABB.Gh.Components.CodeGeneration
{
    /// <summary>
    /// RobotComponents Message Box Component.
    /// Right-click → "Override Variable Name" adds an optional input (after Buttons) to override the
    /// name of the btnRes variable that holds the answer, default msgBoxAnswer.
    /// </summary>
    public class MessageBoxComponent : GH_RobotComponent, IGH_VariableParameterComponent
    {
        #region fields
        private bool _expire = false;
        private const int _staticInputCount = 3;
        List<string> _buttonNames = new List<string>();
        int _numButtons = 0;

        private bool _variableNameInputParam = false;
        private const string _variableNameParamName = "Variable Name";
        private const string _defaultVariableName = "msgBoxAnswer";

        // Right-click input, inserted after Buttons (index _staticInputCount) when switched on.
        private readonly Param_String _variableNameParam = new Param_String
        {
            Name = _variableNameParamName,
            NickName = "VN",
            Description = "Overrides the name of the btnRes variable that holds the message box answer, " +
                          $"instead of the default {_defaultVariableName}. Give each Message Box that goes " +
                          "into the same RAPID Generator its own name.",
            Access = GH_ParamAccess.item,
            Optional = true
        };

        // The answer variable name this instance wrote at its last solution, read by the other Message
        // Boxes on the canvas to find shared names. Null until the first solution.
        private string _variableName = null;
        #endregion

        /// <summary>
        /// Each implementation of GH_Component must provide a public constructor without any arguments.
        /// Category represents the Tab in which the component will appear, Subcategory the panel.
        /// If you use non-existing tab or panel names, new tabs/panels will automatically be created.
        /// </summary>
        public MessageBoxComponent() : base("Message Box", "MB", "Advanced RAPID Features",
            "Calls a message box. Different buttons call different code segments. Right-click to override " +
            "the name of the answer variable (default msgBoxAnswer).")
        {
        }

        /// <inheritdoc/>
        public override IReadOnlyList<(string Name, string NickName)> OptionalParameterDefaults => new[]
        {
            (_variableNameParamName, "VN"),
        };

        /// <summary>
        /// Index of the first button input: after the static inputs and, when shown, the Variable Name input.
        /// </summary>
        private int ButtonInputStart
        {
            get { return _staticInputCount + (_variableNameInputParam ? 1 : 0); }
        }

        /// <summary>
        /// Registers all the input parameters for this component.
        /// </summary>
        protected override void RegisterInputParams(GH_InputParamManager pManager)
        {
            pManager.AddTextParameter("Header", "H", "Header of the message box.", GH_ParamAccess.item);
            pManager.AddTextParameter("Message", "M", "Message to be shown in the message box.", GH_ParamAccess.list);
            pManager.AddTextParameter("Buttons", "B", "Buttons to be shown in the message box. Each button will generate input to execute a set of actions specific to this button press.", GH_ParamAccess.list);
        }

        /// <summary>
        /// Determines whether a parameter can be inserted at the specified index on the given side.
        /// </summary>
        /// <remarks>Returns <see langword="false"/> if the component is in a trap state or if the
        /// specified side is not <see cref="GH_ParameterSide.Input"/>.</remarks>
        /// <param name="side">The side of the component to check for parameter insertion. Only <see cref="GH_ParameterSide.Input"/> is
        /// supported.</param>
        /// <param name="index">The zero-based index at which to check for parameter insertion.</param>
        /// <returns><see langword="true"/> if a parameter can be inserted at the specified index on the input side; otherwise,
        /// <see langword="false"/>.</returns>
        public bool CanInsertParameter(GH_ParameterSide side, int index)
        {
            return false;
        }

        /// <summary>
        /// Determines whether a parameter at the specified index can be removed from the given side of the component.
        /// </summary>
        /// <remarks>A parameter can only be removed from the input side if there is more than one input
        /// parameter and the component is not in a trap state.</remarks>
        /// <param name="side">The side of the component (<see cref="GH_ParameterSide"/>) from which to attempt removal. Only <see
        /// cref="GH_ParameterSide.Input"/> is supported.</param>
        /// <param name="index">The zero-based index of the parameter to remove.</param>
        /// <returns><see langword="true"/> if the parameter can be removed from the specified side and index; otherwise, <see
        /// langword="false"/>.</returns>
        public bool CanRemoveParameter(GH_ParameterSide side, int index)
        {
            return false;
        }

        /// <summary>
        /// Removes the parameter at the specified index from the given side of the component.
        /// </summary>
        /// <param name="side">The side of the component from which to remove the parameter. </param>
        /// <param name="index">The zero-based index of the parameter to remove on the specified side.</param>
        /// <returns><see langword="true"/> if the parameter was successfully removed; otherwise, <see langword="false"/>.</returns>
        public bool DestroyParameter(GH_ParameterSide side, int index)
        {
            return true;
        }

        /// <summary>
        /// Creates a new Code Line parameter To specify actions executen on a button click at the specified side and index.
        /// </summary>
        /// <param name="side">The parameter side (input or output) where the new parameter will be added.</param>
        /// <param name="index">The zero-based index indicating the position of the parameter on the specified side.</param>
        /// <returns>An <see cref="IGH_Param"/> representing a string argument at the given side and index.</returns>
        public IGH_Param CreateParameter(GH_ParameterSide side, int index)
        {
            var param = new Param_Action
            {
                Name = $"Actions {_buttonNames[index - ButtonInputStart]}",
                NickName = $"btn_{index - ButtonInputStart + 1}",
                Description = "Actions to execute when this button is clicked.",
                Access = GH_ParamAccess.list,
                Optional = true
            };
            return param;
        }

        /// <summary>
        /// Renames input parameters to maintain consistent naming after parameters are added or removed.
        /// </summary>
        /// <remarks>This method updates the <c>Name</c> and <c>NickName</c> properties of each input
        /// parameter in the <c>Params.Input</c> collection, assigning sequential names based on their current order.
        /// Call this method after modifying the input parameter list to ensure that parameter names remain clear and
        /// predictable for users and downstream consumers.</remarks>
        public void VariableParameterMaintenance()
        {
            int start = ButtonInputStart;
            for (int i = start; i < Params.Input.Count; i++)
            {
                if (i - start >= _buttonNames.Count) return;

                Params.Input[i].Name = $"Actions {_buttonNames[i - start]}";
                Params.Input[i].NickName = $"btn_{i - start + 1}";
                HelperMethods.ApplyFullNamesPreference(Params.Input[i]);
            }
        }

        /// <summary>
        /// Registers all the output parameters for this component.
        /// </summary>
        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.RegisterParam(new Param_Action(), "Message Box", "MB", "Code to prompt message box and react to user input.", GH_ParamAccess.list);
        }

        /// <summary>
        /// This is the method that actually does the work.
        /// </summary>
        /// <param name="DA">The DA object can be used to retrieve data from input parameters and 
        /// to store data in output parameters.</param>
        protected override void SolveInstance(IGH_DataAccess DA)
        {
            int buttonStart = ButtonInputStart;
            _numButtons = Params.Input.Count - buttonStart;

            //Input variables
            string header = string.Empty;
            List<string> message = new List<string>();
            List<string> buttons = new List<string>();
            List<List<IAction>> btnActions = new List<List<IAction>>();

            // Catch the input data
            if (!DA.GetData(0, ref header)) { return; }
            if (!DA.GetDataList(1, message)) { return; }
            if (!DA.GetDataList(2, buttons)) { return; }

            // Optional override of the answer variable name (right-click → Override Variable Name)
            string variableName = _defaultVariableName;
            if (_variableNameInputParam)
            {
                string variableNameOverride = null;
                DA.GetData(_staticInputCount, ref variableNameOverride);

                if (!string.IsNullOrWhiteSpace(variableNameOverride))
                {
                    variableName = variableNameOverride.Trim();

                    if (!RobotComponents.ABB.Utils.HelperMethods.IsValidRapidIdentifier(variableName))
                    {
                        AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,
                            $"Variable Name \"{variableName}\" is not a valid RAPID identifier.");
                    }
                }
            }

            UpdateSharedVariableNameHint(variableName);

            // One entry per button input, in button order. A button without actions gets an empty
            // list instead of being skipped, so that entry i always belongs to button i + 1 (the
            // value UIMessageBox returns for it).
            for (int i = buttonStart; i < Params.Input.Count; i++)
            {
                List<IAction> list = new List<IAction>();
                DA.GetDataList(i, list);
                list.RemoveAll(action => action == null);
                btnActions.Add(list);
            }

            //Generate/Mainain button-specific inputs
            _buttonNames = buttons;
            if (buttons.Count > _numButtons)
            {
                for (int i = _numButtons; i < buttons.Count; ++i)
                {
                    Params.RegisterInputParam(CreateParameter(GH_ParameterSide.Input, i + buttonStart));
                }

                Params.OnParametersChanged();
                VariableParameterMaintenance();
                _numButtons = buttons.Count;
                _expire = true;
                return;
            }
            else if (buttons.Count < _numButtons)
            {
                UpdateVariableParameters();

                _expire = true;
                return;
            }

            if (_expire)
            {
                _expire = false;
                ExpireSolution(true);
                return;
            }

            //Generate Code Lines
            List<IAction> msgBoxCode = new List<IAction>();
            string msgArray = $"\"{message[0]}\"";
            string btnArray = $"\"{buttons[0]}\"";

            for (int i = 1; i < message.Count; ++i)
                msgArray += $", \"{message[i]}\"";

            for (int i = 1; i < buttons.Count; ++i)
                btnArray += $", \"{buttons[i]}\"";

            msgBoxCode.Add(new CodeLine($"LOCAL VAR btnRes {variableName};", CodeType.Declaration));
            msgBoxCode.Add(new CodeLine($"{variableName} := UIMessageBox(\\Header:=\"{header}\" \\MsgArray:=[{msgArray}] \\BtnArray:=[{btnArray}]);"));

            // TEST/CASE/ENDTEST instead of a chain of IF msgBoxAnswer = n THEN ... ENDIF blocks --
            // msgBoxAnswer only ever holds one value at a time, so a TEST expression (RAPID's
            // equivalent of a switch/case, no fall-through and no BREAK needed between cases) is
            // both the more idiomatic RAPID construct here and matches what actual RAPID code for
            // this exact UIMessageBox/msgBoxAnswer pattern conventionally looks like.
            // The CASE number is the button's position (UIMessageBox returns 1 for the first
            // button, 2 for the second, ...), not a count of the buttons that have actions.
            // Buttons without actions get no CASE; if no button has actions, no TEST is written.
            if (btnActions.Exists(list => list.Count > 0))
            {
                msgBoxCode.Add(new CodeLine($"TEST {variableName}", CodeType.Instruction));

                for (int i = 0; i < btnActions.Count; i++)
                {
                    if (btnActions[i].Count == 0) { continue; }

                    msgBoxCode.Add(new CodeLine($"CASE {i + 1}:", CodeType.Instruction));
                    foreach (IAction action in btnActions[i])
                    {
                        IAction dup = action.DuplicateAction();
                        dup.IndentationLevel = action.IndentationLevel + 1;
                        msgBoxCode.Add(dup);
                    }
                }

                msgBoxCode.Add(new CodeLine("ENDTEST", CodeType.Instruction));
            }

            //Set Output
            HelperMethods.SetActionList(this, DA, 0, msgBoxCode);
        }

        /// <summary>
        /// Updates the set of variable input parameters. Interrupts (Traps) do not support arguments.
        /// </summary>
        /// <remarks>This method schedules the update operation and triggers parameter change
        /// notifications. If the document context is unavailable, no update occurs.</remarks>
        private void UpdateVariableParameters()
        {
            var doc = OnPingDocument();
            if (doc == null) return;
            _numButtons = _buttonNames.Count;

            doc.ScheduleSolution(5, d =>
            {
                while (Params.Input.Count > _numButtons + ButtonInputStart)
                {
                    Params.UnregisterInputParameter(Params.Input[Params.Input.Count - 1], true);
                }

                VariableParameterMaintenance();
            });

        }

        /// <summary>
        /// Adds a remark when other Message Boxes on the canvas write the same answer variable. They may
        /// go into different RAPID Generators, which is fine, so this is a hint and not a warning.
        /// </summary>
        /// <remarks>
        /// When this instance's name changes, the other Message Boxes that already have a solution are
        /// expired in a scheduled solution so their hint follows. Their own name doesn't change by that,
        /// so they don't expire this one again.
        /// </remarks>
        /// <param name="variableName"> The answer variable name this instance writes. </param>
        private void UpdateSharedVariableNameHint(string variableName)
        {
            GH_Document doc = OnPingDocument();
            if (doc == null) { return; }

            List<MessageBoxComponent> others = doc.Objects
                .OfType<MessageBoxComponent>()
                .Where(x => !ReferenceEquals(x, this) && !x.Locked)
                .ToList();

            int shared = others.Count(x => string.Equals(x._variableName ?? _defaultVariableName, variableName, StringComparison.OrdinalIgnoreCase));

            if (shared > 0)
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Remark,
                    $"{shared} other Message Box{(shared == 1 ? "" : "es")} on this canvas also write{(shared == 1 ? "s" : "")} the answer to \"{variableName}\". " +
                    "If they go into the same RAPID Generator, they share that variable: right-click → Override Variable Name " +
                    "to give each Message Box its own name.");
            }

            bool changed = !string.Equals(_variableName, variableName, StringComparison.OrdinalIgnoreCase);
            _variableName = variableName;

            if (changed)
            {
                List<MessageBoxComponent> solved = others.Where(x => x._variableName != null).ToList();
                if (solved.Count > 0)
                {
                    doc.ScheduleSolution(5, d => solved.ForEach(x => x.ExpireSolution(false)));
                }
            }
        }

        /// <summary>
        /// Forgets the answer variable name when this instance leaves a document, so the other Message
        /// Boxes stop counting it; they update at their next solution.
        /// </summary>
        public override void RemovedFromDocument(GH_Document document)
        {
            _variableName = null;
            base.RemovedFromDocument(document);
        }

        #region menu items
        /// <summary>
        /// Appends the "Override Variable Name" toggle to the right-click context menu.
        /// </summary>
        protected override void AppendAdditionalComponentMenuItems(ToolStripDropDown menu)
        {
            Menu_AppendSeparator(menu);
            Menu_AppendItem(menu, "Override Variable Name", MenuItemClickVariableName, true, _variableNameInputParam);
            base.AppendAdditionalComponentMenuItems(menu);
        }

        private void MenuItemClickVariableName(object sender, EventArgs e)
        {
            RecordUndoEvent("Override Variable Name");
            _variableNameInputParam = !_variableNameInputParam;

            if (_variableNameInputParam)
            {
                HelperMethods.ApplyFullNamesPreference(_variableNameParam);
                Params.RegisterInputParam(_variableNameParam, _staticInputCount);
            }
            else
            {
                IGH_Param param = Params.Input[_staticInputCount];
                Params.UnregisterInputParameter(param, true);
            }

            Params.OnParametersChanged();
            ExpireSolution(true);
        }
        #endregion

        #region serialization
        /// <summary>
        /// Add our own fields. Needed for (de)serialization of the variable input parameter.
        /// </summary>
        /// <param name="writer"> Provides access to a subset of GH_Chunk methods used for writing archives. </param>
        /// <returns> True on success, false on failure. </returns>
        public override bool Write(GH_IWriter writer)
        {
            writer.SetBoolean("VariableNameInputParam", _variableNameInputParam);
            return base.Write(writer);
        }

        /// <summary>
        /// Read our own fields. Needed for (de)serialization of the variable input parameter.
        /// </summary>
        /// <param name="reader"> Provides access to a subset of GH_Chunk methods used for reading archives. </param>
        /// <returns> True on success, false on failure. </returns>
        public override bool Read(GH_IReader reader)
        {
            _variableNameInputParam = reader.ItemExists("VariableNameInputParam") && reader.GetBoolean("VariableNameInputParam");
            return base.Read(reader);
        }
        #endregion

        #region properties
        /// <summary>
        /// Override the component exposure (makes the tab subcategory).
        /// Can be set to hidden, primary, secondary, tertiary, quarternary, quinary, senary, septenary and obscure
        /// </summary>
        public override GH_Exposure Exposure
        {
            get { return GH_Exposure.tertiary; }
        }

        /// <summary>
        /// Gets whether this object is obsolete.
        /// </summary>
        public override bool Obsolete
        {
            get { return false; }
        }

        /// <summary>
        /// Provides an Icon for every component that will be visible in the User Interface.
        /// Icons need to be 24x24 pixels.
        /// </summary>
        protected override System.Drawing.Bitmap Icon
        {
            get { return Properties.Resources.MessageBox_Icon; }
        }

        /// <summary>
        /// Each component must have a unique Guid to identify it. 
        /// It is vital this Guid doesn't change otherwise old ghx files 
        /// that use the old ID will partially fail during loading.
        /// </summary>
        public override Guid ComponentGuid
        {
            get { return new Guid("A7B2D4E8-9F3C-4A1B-8E6D-2C5F8B3A9D7E"); }
        }
        #endregion
    }
}
