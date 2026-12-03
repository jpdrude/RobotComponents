// SPDX-License-Identifier: GPL-3.0-or-later
// This file is part of Robot Components
// Project: https://github.com/RobotComponents/RobotComponents
//
// Copyright (c) 2018-2020 EDEK Uni Kassel
// Copyright (c) 2020-2026 Arjen Deetman
//
// Authors:
//   - Gabriel Rumph (2018-2020)
//   - Benedikt Wannemacher (2018-2020)
//   - Arjen Deetman (2019-2026)
//
// For license details, see the LICENSE file in the project root.

// System Libs
using GH_IO.Serialization;
// Grasshopper Libs
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Types;
using Rhino.Display;
// Rhino Libs
using Rhino.Geometry;
using RobotComponents.ABB.Actions;
using RobotComponents.ABB.Actions.Instructions;
using RobotComponents.ABB.Definitions;
using RobotComponents.ABB.Enumerations;
using RobotComponents.ABB.Gh.Parameters.Actions;
using RobotComponents.ABB.Gh.Parameters.Actions.Declarations;
using RobotComponents.ABB.Gh.Parameters.Actions.Instructions;
using RobotComponents.ABB.Gh.Parameters.Definitions;
using RobotComponents.ABB.Gh.Utils;
// RobotComponents Libs
using RobotComponents.ABB.Kinematics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Policy;
using System.Windows.Forms;

namespace RobotComponents.ABB.Gh.Components.Simulation
{
    /// <summary>
    /// RobotComponents Path Generator component.
    /// </summary>
    public class PathGeneratorComponent : GH_RobotComponent, IGH_VariableParameterComponent
    {
        #region fields
        private readonly List<PathGenerator> _pathGenerators = new List<PathGenerator>();
        private readonly List<ForwardKinematics> _forwardKinematics = new List<ForwardKinematics>();
        private readonly List<bool> _calculated = new List<bool>();
        private readonly List<double> _interpolations = new List<double>();
        private readonly List<int> _lastInputHash = new List<int>();
        private bool _outputPath = true;
        private bool _outputMovement = false;
        private bool _outputMovements = false;
        private bool _outputRobotEndPlane = false;
        private bool _outputRobotEndPlanes = false;
        private bool _outputRobotJointPosition = false;
        private bool _outputRobotJointPositions = false;
        private bool _outputConfigurationData = false;
        private bool _outputConfigurationDatas = false;
        private bool _outputExternalAxisPlanes = false;
        private bool _outputExternalJointPosition = false;
        private bool _outputExternalJointPositions = false;
        private bool _outputProgramTime = false;
        private bool _outputErrorMessages = false;
        private bool _outputMesh = false;
        private bool _previewPath = true;
        private bool _previewMesh = true;
        #endregion

        /// <summary>
        /// Each implementation of GH_Component must provide a public constructor without any arguments.
        /// Category represents the Tab in which the component will appear, Subcategory the panel. 
        /// If you use non-existing tab or panel names, new tabs/panels will automatically be created.
        /// </summary>
        public PathGeneratorComponent() : base("Path Generator", "PG", "Simulation",
              "Generates and displays an approximation of the movement path for a defined ABB robot based on a list of Actions.")
        {
            // Create the component label with a message
            Message = "EXTENDABLE";

            // _variableOutputParameters (field initializer, already populated by this point) holds
            // every optional output this component can ever show, constructed fresh right here for
            // this instance -- exactly the "nothing to protect yet" moment ApplyFullNamesPreference
            // is meant for. Index 0 ("Path") is registered by RegisterOutputParams, but it is listed
            // too: GH's own Draw Full Names conversion only converts a parameter whose NickName still
            // matches a freshly constructed reference instance, and the loop below gives that
            // reference the current preference already, so "Path" was skipped (issue #2). The rest
            // (1-14) are added later via the right-click menu, at which point they're just re-registered as-is (see
            // AddOutputParameter) with no further Name/NickName changes -- so this is also the only
            // safe point to apply the preference without risking overwriting a name the user
            // customized after showing one of them.
            //
            // Snapshot the true, unmutated defaults into _optionalParameterDefaults BEFORE that
            // loop runs -- OptionalParameterDefaults must always report the real original short
            // nicknames for RobotComponentsPriority's retroactive sweep to compare against, never
            // whatever the loop below may have already expanded them to.
            _optionalParameterDefaults = _variableOutputParameters.Select(p => (p.Name, p.NickName)).ToList();

            for (int i = 0; i < _variableOutputParameters.Length; i++)
            {
                HelperMethods.ApplyFullNamesPreference(_variableOutputParameters[i]);
            }
        }

        /// <inheritdoc/>
        public override IReadOnlyList<(string Name, string NickName)> OptionalParameterDefaults
            => _optionalParameterDefaults;
        private readonly IReadOnlyList<(string Name, string NickName)> _optionalParameterDefaults;

        /// <summary>
        /// Stores the variable output parameters in an array.
        /// </summary>
        private readonly IGH_Param[] _variableOutputParameters = new IGH_Param[15]
        {
            new Param_Curve() { Name = "Path", NickName = "P", Description = "The whole tool path as list with curves", Access = GH_ParamAccess.list},
            new Param_Movement() { Name = "Movement", NickName = "M", Description = "The current move object.", Access = GH_ParamAccess.item},
            new Param_Movement() { Name = "Movements", NickName = "Ms", Description = "The move objects of the whole path.", Access = GH_ParamAccess.list},
            new Param_Plane() { Name = "Robot End Plane", NickName = "EP", Description = "The current position and orientation of tool TCP", Access = GH_ParamAccess.item},
            new Param_Plane() { Name = "Robot End Planes", NickName = "EPs", Description = "The positions and orientations of the tool TCP of the whole path", Access = GH_ParamAccess.list},
            new Param_RobotJointPosition() { Name = "Robot Joint Position", NickName = "RJ", Description = "The current Robot Joint Position", Access = GH_ParamAccess.item},
            new Param_RobotJointPosition() { Name = "Robot Joint Positions", NickName = "RJs", Description = "The Robot Joint Positions of the whole path", Access = GH_ParamAccess.list},
            new Param_ConfigurationData() { Name = "Configuration Data", NickName = "CD", Description = "The current Configuration Data", Access = GH_ParamAccess.item},
            new Param_ConfigurationData() { Name = "Configuration Datas", NickName = "CDs", Description = "The Configuration Datas of the whole path", Access = GH_ParamAccess.list},
            new Param_Plane() { Name = "External Axis Planes", NickName = "EAP", Description = "The current position and orientation of the external axes", Access = GH_ParamAccess.list},
            new Param_ExternalJointPosition() { Name = "External Joint Position", NickName = "EJ", Description = "The current External Joint Position", Access = GH_ParamAccess.item},
            new Param_ExternalJointPosition() { Name = "External Joint Positions", NickName = "EJs", Description = "The External Joint Positions of the whole path", Access = GH_ParamAccess.list},
            new Param_Number() { Name = "Time", NickName = "T", Description = "An estimation of the program time in minutes", Access = GH_ParamAccess.item},
            new Param_String() { Name = "Error Messages", NickName = "E", Description = "The error messages collected during the generation of the path", Access = GH_ParamAccess.list},
            new Param_Mesh() { Name = "Posed Meshes", NickName = "PM", Description = "Posed Robot and External Axis meshes.", Access = GH_ParamAccess.tree},
        };

        /// <summary>
        /// Registers all the input parameters for this component.
        /// </summary>
        protected override void RegisterInputParams(GH_InputParamManager pManager)
        {
            pManager.AddParameter(new Param_Robot(), "Robot", "R", "Robot as Robot", GH_ParamAccess.item);
            pManager.AddParameter(new Param_Action(), "Actions", "A", "Actions as a list with Actions", GH_ParamAccess.list);
            pManager.AddIntegerParameter("Interpolations", "I", "Interpolations as Int", GH_ParamAccess.item, 5);
            pManager.AddNumberParameter("Animation Slider", "AS", "Animation Slider as number (0.0 - 1.0)", GH_ParamAccess.item, 0.0);
            pManager.AddBooleanParameter("Update", "U", "If set to true, path will be constantly recalculated.", GH_ParamAccess.item, true);
        }

        /// <summary>
        /// Registers all the output parameters for this component.
        /// </summary>
        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            AddOutputParameter(0);
        }

        /// <summary>
        /// Override this method if you want to be called before the first call to SolveInstance.
        /// </summary>
        protected override void BeforeSolveInstance()
        {
            base.BeforeSolveInstance();

            _forwardKinematics.Clear();
            _interpolations.Clear();
        }

        /// <summary>
        /// This is the method that actually does the work.
        /// </summary>
        /// <param name="DA">The DA object can be used to retrieve data from input parameters and 
        /// to store data in output parameters.</param>
        protected override void SolveInstance(IGH_DataAccess DA)
        {
            // Input variables
            Robot robot = new Robot();
            List<RobotComponents.ABB.Actions.IAction> actions = new List<RobotComponents.ABB.Actions.IAction>();
            int interpolations = 0;
            double interpolationSlider = 0;
            bool update = false;

            // Catch the input data
            if (!DA.GetData(0, ref robot)) { return; }
            if (!DA.GetDataList(1, actions)) { return; }
            if (!DA.GetData(2, ref interpolations)) { return; }
            if (!DA.GetData(3, ref interpolationSlider)) { return; }
            if (!DA.GetData(4, ref update)) { return; }

            //Generate Input Hash
            int inputHash = CreateInputHash(actions, interpolations, robot);


            // Interpolations
            _interpolations.Add(interpolationSlider);

            // Create forward kinematics for mesh display
            ForwardKinematics forwardKinematics = new ForwardKinematics(robot);

            // Fill list if needed
            while (_calculated.Count <= DA.Iteration)
            {
                _calculated.Add(false);
            }
            while (_pathGenerators.Count <= DA.Iteration)
            {
                _pathGenerators.Add(null);
            }
            while (_lastInputHash.Count <= DA.Iteration)
            {
                _lastInputHash.Add(0);
            }


            // Update the path
            if ((update == true && inputHash != _lastInputHash[DA.Iteration]) | _calculated[DA.Iteration] == false)
            {
                // Create the path generator
                _pathGenerators[DA.Iteration] = new PathGenerator(robot);

                // Re-calculate the path
                _pathGenerators[DA.Iteration].Calculate(actions, interpolations);

                // Makes sure that there is always a calculated solution
                _calculated[DA.Iteration] = true;

                //Sets the last input hash
                _lastInputHash[DA.Iteration] = inputHash;
            }

            // Get the index number of the current target
            int index = (int)((_pathGenerators[DA.Iteration].Planes.Count - 1) * interpolationSlider);

            // Configuration quadrants that can't be reached: only for the target the slider points to
            foreach (string warning in _pathGenerators[DA.Iteration].GetConfigurationWarnings(index))
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, warning);
            }

            // Calculate forward kinematics
            if (_previewMesh == true | _outputMesh == true)
            {
                forwardKinematics.HideMesh = false;
            }
            else
            {
                forwardKinematics.HideMesh = true;
            }

            forwardKinematics.Calculate(_pathGenerators[DA.Iteration].RobotJointPositions[index], _pathGenerators[DA.Iteration].ExternalJointPositions[index]);

            // Show error messages
            if (_pathGenerators[DA.Iteration].ErrorText.Count != 0)
            {
                for (int i = 0; i < _pathGenerators[DA.Iteration].ErrorText.Count; i++)
                {
                    AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, _pathGenerators[DA.Iteration].ErrorText[i]);
                    if (i == 30) { break; }
                }
            }

            // Show remarks (e.g. the first movement not being an absolute joint movement) as a
            // hint rather than a warning, matching RAPIDGeneratorComponent.
            if (_pathGenerators[DA.Iteration].RemarksText.Count != 0)
            {
                for (int i = 0; i < _pathGenerators[DA.Iteration].RemarksText.Count; i++)
                {
                    AddRuntimeMessage(GH_RuntimeMessageLevel.Remark, _pathGenerators[DA.Iteration].RemarksText[i]);
                }
            }

            // Add to list with FK
            _forwardKinematics.Add(forwardKinematics);

            // Output Parameters
            int ind;
            if (Params.Output.Any(x => IsOptionalParameter(x, _variableOutputParameters[0])))
            {
                ind = Params.Output.FindIndex(x => IsOptionalParameter(x, _variableOutputParameters[0]));
                DA.SetDataList(ind, _pathGenerators[DA.Iteration].Paths);
            }
            if (Params.Output.Any(x => IsOptionalParameter(x, _variableOutputParameters[1])))
            {
                ind = Params.Output.FindIndex(x => IsOptionalParameter(x, _variableOutputParameters[1]));
                DA.SetData(ind, _pathGenerators[DA.Iteration].Movements[index]);
            }
            if (Params.Output.Any(x => IsOptionalParameter(x, _variableOutputParameters[2])))
            {
                ind = Params.Output.FindIndex(x => IsOptionalParameter(x, _variableOutputParameters[2]));
                DA.SetDataList(ind, _pathGenerators[DA.Iteration].Movements);
            }
            if (Params.Output.Any(x => IsOptionalParameter(x, _variableOutputParameters[3])))
            {
                ind = Params.Output.FindIndex(x => IsOptionalParameter(x, _variableOutputParameters[3]));
                DA.SetData(ind, _pathGenerators[DA.Iteration].Planes[index]);
            }
            if (Params.Output.Any(x => IsOptionalParameter(x, _variableOutputParameters[4])))
            {
                ind = Params.Output.FindIndex(x => IsOptionalParameter(x, _variableOutputParameters[4]));
                DA.SetDataList(ind, _pathGenerators[DA.Iteration].Planes);
            }
            if (Params.Output.Any(x => IsOptionalParameter(x, _variableOutputParameters[5])))
            {
                ind = Params.Output.FindIndex(x => IsOptionalParameter(x, _variableOutputParameters[5]));
                DA.SetData(ind, _pathGenerators[DA.Iteration].RobotJointPositions[index]);
            }
            if (Params.Output.Any(x => IsOptionalParameter(x, _variableOutputParameters[6])))
            {
                ind = Params.Output.FindIndex(x => IsOptionalParameter(x, _variableOutputParameters[6]));
                DA.SetDataList(ind, _pathGenerators[DA.Iteration].RobotJointPositions);
            }
            if (Params.Output.Any(x => IsOptionalParameter(x, _variableOutputParameters[7])))
            {
                ind = Params.Output.FindIndex(x => IsOptionalParameter(x, _variableOutputParameters[7]));
                DA.SetData(ind, _pathGenerators[DA.Iteration].ConfigurationDatas[index]);
            }
            if (Params.Output.Any(x => IsOptionalParameter(x, _variableOutputParameters[8])))
            {
                ind = Params.Output.FindIndex(x => IsOptionalParameter(x, _variableOutputParameters[8]));
                DA.SetDataList(ind, _pathGenerators[DA.Iteration].ConfigurationDatas);
            }
            if (Params.Output.Any(x => IsOptionalParameter(x, _variableOutputParameters[9])))
            {
                ind = Params.Output.FindIndex(x => IsOptionalParameter(x, _variableOutputParameters[9]));
                DA.SetDataList(ind, forwardKinematics.PosedExternalAxisPlanes);
            }
            if (Params.Output.Any(x => IsOptionalParameter(x, _variableOutputParameters[10])))
            {
                ind = Params.Output.FindIndex(x => IsOptionalParameter(x, _variableOutputParameters[10]));
                DA.SetData(ind, _pathGenerators[DA.Iteration].ExternalJointPositions[index]);
            }
            if (Params.Output.Any(x => IsOptionalParameter(x, _variableOutputParameters[11])))
            {
                ind = Params.Output.FindIndex(x => IsOptionalParameter(x, _variableOutputParameters[11]));
                DA.SetDataList(ind, _pathGenerators[DA.Iteration].ExternalJointPositions);
            }
            if (Params.Output.Any(x => IsOptionalParameter(x, _variableOutputParameters[12])))
            {
                ind = Params.Output.FindIndex(x => IsOptionalParameter(x, _variableOutputParameters[12]));
                DA.SetData(ind, _pathGenerators[DA.Iteration].ProgramTime / 60);
            }
            if (Params.Output.Any(x => IsOptionalParameter(x, _variableOutputParameters[13])))
            {
                ind = Params.Output.FindIndex(x => IsOptionalParameter(x, _variableOutputParameters[13]));
                DA.SetDataList(ind, _pathGenerators[DA.Iteration].ErrorText);
            }
            if (Params.Output.Any(x => IsOptionalParameter(x, _variableOutputParameters[14])))
            {
                ind = Params.Output.FindIndex(x => IsOptionalParameter(x, _variableOutputParameters[14]));
                DA.SetDataTree(ind, this.GetPosedMeshesDataTree(DA.Iteration));
            }
        }

        /// <summary>
        /// Override this method if you want to be called after the last call to SolveInstance.
        /// </summary>
        protected override void AfterSolveInstance()
        {
            base.AfterSolveInstance();

            if (RunCount != -1)
            {
                if (_pathGenerators.Count > RunCount)
                {
                    _pathGenerators.RemoveRange(RunCount, _pathGenerators.Count - RunCount);
                }

                if (_calculated.Count > RunCount)
                {
                    _calculated.RemoveRange(RunCount, _calculated.Count - RunCount);
                }
            }
        }

        #region properties
        /// <summary>
        /// Override the component exposure (makes the tab subcategory).
        /// Can be set to hidden, primary, secondary, tertiary, quarternary, quinary, senary, septenary, dropdown and obscure
        /// </summary>
        public override GH_Exposure Exposure
        {
            get { return GH_Exposure.primary; }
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
            get { return Properties.Resources.PathGen_Icon; }
        }

        /// <summary>
        /// Each component must have a unique Guid to identify it. 
        /// It is vital this Guid doesn't change otherwise old ghx files 
        /// that use the old ID will partially fail during loading.
        /// </summary>
        public override Guid ComponentGuid
        {
            get { return new Guid("8EFB8932-41EB-48EF-8B09-798843A8610C"); }
        }
        #endregion

        #region menu item
        /// <summary>
        /// Adds the additional items to the context menu of the component. 
        /// </summary>
        /// <param name="menu"> The context menu of the component. </param>
        protected override void AppendAdditionalComponentMenuItems(ToolStripDropDown menu)
        {
            Menu_AppendSeparator(menu);
            Menu_AppendItem(menu, "Preview Path", MenuItemClickPreviewPath, true, _previewPath);
            Menu_AppendItem(menu, "Preview Posed Meshes", MenuItemClickPreviewMesh, true, _previewMesh);
            Menu_AppendSeparator(menu);
            Menu_AppendItem(menu, "Output current Movement", MenuItemClickOutputMovement, true, _outputMovement);
            Menu_AppendItem(menu, "Output all Movements", MenuItemClickOutputMovements, true, _outputMovements);
            Menu_AppendItem(menu, "Output current Robot End Plane", MenuItemClickOutputRobotEndPlane, true, _outputRobotEndPlane);
            Menu_AppendItem(menu, "Output all Robot End Planes", MenuItemClickOutputRobotEndPlanes, true, _outputRobotEndPlanes);
            Menu_AppendItem(menu, "Output current Robot Joint Position", MenuItemClickOutputRobotJointPosition, true, _outputRobotJointPosition);
            Menu_AppendItem(menu, "Output all Robot Joint Positions", MenuItemClickOutputRobotJointPositions, true, _outputRobotJointPositions);
            Menu_AppendItem(menu, "Output current Configuration Data", MenuItemClickOutputConfigurationData, true, _outputConfigurationData);
            Menu_AppendItem(menu, "Output all Configuration Datas", MenuItemClickOutputConfigurationDatas, true, _outputConfigurationDatas);
            Menu_AppendItem(menu, "Output current External Axis Planes", MenuItemClickOutputExternalAxisPlanes, true, _outputExternalAxisPlanes);
            Menu_AppendItem(menu, "Output current External Joint Position", MenuItemClickOutputExternalJointPosition, true, _outputExternalJointPosition);
            Menu_AppendItem(menu, "Output all External Joint Positions", MenuItemClickOutputExternalJointPositions, true, _outputExternalJointPositions);
            Menu_AppendItem(menu, "Output Program Time", MenuItemClickOutputProgramTime, true, _outputProgramTime);
            Menu_AppendItem(menu, "Output all Error Messages", MenuItemClickOutputErrorMessages, true, _outputErrorMessages);
            Menu_AppendItem(menu, "Output Posed Meshes", MenuItemClickOutputMesh, true, _outputMesh);

            base.AppendAdditionalComponentMenuItems(menu);
        }

        /// <summary>
        /// Handles the event when the custom menu item "Preview Mesh" is clicked. 
        /// </summary>
        /// <param name="sender"> The object that raises the event. </param>
        /// <param name="e"> The event data. </param>
        private void MenuItemClickPreviewMesh(object sender, EventArgs e)
        {
            RecordUndoEvent("Preview Posed Meshes");
            _previewMesh = !_previewMesh;
            ExpirePreview(true);
        }

        /// <summary>
        /// Handles the event when the custom menu item "Preview Path" is clicked. 
        /// </summary>
        /// <param name="sender"> The object that raises the event. </param>
        /// <param name="e"> The event data. </param>
        private void MenuItemClickPreviewPath(object sender, EventArgs e)
        {
            RecordUndoEvent("Preview Path");
            _previewPath = !_previewPath;
            UpdatePathPreview();
            ExpirePreview(true);
        }

        /// <summary>
        /// Handles the event when the custom menu item "Output current Movement" is clicked. 
        /// </summary>
        /// <param name="sender"> The object that raises the event. </param>
        /// <param name="e"> The event data. </param>
        private void MenuItemClickOutputMovement(object sender, EventArgs e)
        {
            RecordUndoEvent("Output current Movement");
            _outputMovement = !_outputMovement;
            AddOutputParameter(1);
        }

        /// <summary>
        /// Handles the event when the custom menu item "Output all Movements" is clicked. 
        /// </summary>
        /// <param name="sender"> The object that raises the event. </param>
        /// <param name="e"> The event data. </param>
        private void MenuItemClickOutputMovements(object sender, EventArgs e)
        {
            RecordUndoEvent("Output all Movements");
            _outputMovements = !_outputMovements;
            AddOutputParameter(2);
        }

        /// <summary>
        /// Handles the event when the custom menu item "Output Robot End Plane" is clicked. 
        /// </summary>
        /// <param name="sender"> The object that raises the event. </param>
        /// <param name="e"> The event data. </param>
        private void MenuItemClickOutputRobotEndPlane(object sender, EventArgs e)
        {
            RecordUndoEvent("Output current Robot End Plane");
            _outputRobotEndPlane = !_outputRobotEndPlane;
            AddOutputParameter(3);
        }

        /// <summary>
        /// Handles the event when the custom menu item "Output Robot End Planes" is clicked. 
        /// </summary>
        /// <param name="sender"> The object that raises the event. </param>
        /// <param name="e"> The event data. </param>
        private void MenuItemClickOutputRobotEndPlanes(object sender, EventArgs e)
        {
            RecordUndoEvent("Output all Robot End Planes");
            _outputRobotEndPlanes = !_outputRobotEndPlanes;
            AddOutputParameter(4);
        }

        /// <summary>
        /// Handles the event when the custom menu item "Output Robot Joint Position" is clicked. 
        /// </summary>
        /// <param name="sender"> The object that raises the event. </param>
        /// <param name="e"> The event data. </param>
        private void MenuItemClickOutputRobotJointPosition(object sender, EventArgs e)
        {
            RecordUndoEvent("Output current Robot Joint Position");
            _outputRobotJointPosition = !_outputRobotJointPosition;
            AddOutputParameter(5);
        }

        /// <summary>
        /// Handles the event when the custom menu item "Output Robot Joint Positions" is clicked. 
        /// </summary>
        /// <param name="sender"> The object that raises the event. </param>
        /// <param name="e"> The event data. </param>
        private void MenuItemClickOutputRobotJointPositions(object sender, EventArgs e)
        {
            RecordUndoEvent("Output all Robot Joint Positions");
            _outputRobotJointPositions = !_outputRobotJointPositions;
            AddOutputParameter(6);
        }

        /// <summary>
        /// Handles the event when the custom menu item "Output Configuration Data" is clicked. 
        /// </summary>
        /// <param name="sender"> The object that raises the event. </param>
        /// <param name="e"> The event data. </param>
        private void MenuItemClickOutputConfigurationData(object sender, EventArgs e)
        {
            RecordUndoEvent("Output current Configuration Data");
            _outputConfigurationData = !_outputConfigurationData;
            AddOutputParameter(7);
        }

        /// <summary>
        /// Handles the event when the custom menu item "Output Configuration Datas" is clicked. 
        /// </summary>
        /// <param name="sender"> The object that raises the event. </param>
        /// <param name="e"> The event data. </param>
        private void MenuItemClickOutputConfigurationDatas(object sender, EventArgs e)
        {
            RecordUndoEvent("Output all Configuration Datas");
            _outputConfigurationDatas = !_outputConfigurationDatas;
            AddOutputParameter(8);
        }

        /// <summary>
        /// Handles the event when the custom menu item "Output External Axis Planes" is clicked. 
        /// </summary>
        /// <param name="sender"> The object that raises the event. </param>
        /// <param name="e"> The event data. </param>
        private void MenuItemClickOutputExternalAxisPlanes(object sender, EventArgs e)
        {
            RecordUndoEvent("Output current External Axis Planes");
            _outputExternalAxisPlanes = !_outputExternalAxisPlanes;
            AddOutputParameter(9);
        }

        /// <summary>
        /// Handles the event when the custom menu item "Output External Joint Position" is clicked. 
        /// </summary>
        /// <param name="sender"> The object that raises the event. </param>
        /// <param name="e"> The event data. </param>
        private void MenuItemClickOutputExternalJointPosition(object sender, EventArgs e)
        {
            RecordUndoEvent("Output current External Joint Position");
            _outputExternalJointPosition = !_outputExternalJointPosition;
            AddOutputParameter(10);
        }

        /// <summary>
        /// Handles the event when the custom menu item "Output External Joint Positions" is clicked. 
        /// </summary>
        /// <param name="sender"> The object that raises the event. </param>
        /// <param name="e"> The event data. </param>
        private void MenuItemClickOutputExternalJointPositions(object sender, EventArgs e)
        {
            RecordUndoEvent("Output all External Joint Positions");
            _outputExternalJointPositions = !_outputExternalJointPositions;
            AddOutputParameter(11);
        }

        /// <summary>
        /// Handles the event when the custom menu item "Output Program Time" is clicked. 
        /// </summary>
        /// <param name="sender"> The object that raises the event. </param>
        /// <param name="e"> The event data. </param>
        private void MenuItemClickOutputProgramTime(object sender, EventArgs e)
        {
            RecordUndoEvent("Output Program Time");
            _outputProgramTime = !_outputProgramTime;
            AddOutputParameter(12);
        }

        /// <summary>
        /// Handles the event when the custom menu item "Output Error Messages" is clicked. 
        /// </summary>
        /// <param name="sender"> The object that raises the event. </param>
        /// <param name="e"> The event data. </param>
        private void MenuItemClickOutputErrorMessages(object sender, EventArgs e)
        {
            RecordUndoEvent("Output all Error Messages");
            _outputErrorMessages = !_outputErrorMessages;
            AddOutputParameter(13);
        }

        /// <summary>
        /// Handles the event when the custom menu item "Output Posed Meshes" is clicked. 
        /// </summary>
        /// <param name="sender"> The object that raises the event. </param>
        /// <param name="e"> The event data. </param>
        private void MenuItemClickOutputMesh(object sender, EventArgs e)
        {
            RecordUndoEvent("Output Posed Meshes");
            _outputMesh = !_outputMesh;
            AddOutputParameter(14);

            // Disable default mesh preview
            if (_outputMesh == true)
            {
                IGH_Param param = Params.Output.Find(x => IsOptionalParameter(x, _variableOutputParameters[14]));

                if (param is IGH_PreviewObject previewObject)
                {
                    previewObject.Hidden = true;
                }
            }
        }

        /// <summary>
        /// Add our own fields. Needed for (de)serialization of the variable input parameters.
        /// </summary>
        /// <param name="writer"> Provides access to a subset of GH_Chunk methods used for writing archives. </param>
        /// <returns> True on success, false on failure. </returns>
        public override bool Write(GH_IWriter writer)
        {
            writer.SetBoolean("Preview Path", _previewPath);
            writer.SetBoolean("Preview Posed Meshes", _previewMesh);
            writer.SetBoolean("Output Path", _outputPath);
            writer.SetBoolean("Output Movement", _outputMovement);
            writer.SetBoolean("Output Movements", _outputMovements);
            writer.SetBoolean("Output Robot End Plane", _outputRobotEndPlane);
            writer.SetBoolean("Output Robot End Planes", _outputRobotEndPlanes);
            writer.SetBoolean("Output Robot Joint Position", _outputRobotJointPosition);
            writer.SetBoolean("Output Robot Joint Positions", _outputRobotJointPositions);
            writer.SetBoolean("Output Configuration Data", _outputConfigurationData);
            writer.SetBoolean("Output Configuration Datas", _outputConfigurationDatas);
            writer.SetBoolean("Output External Axis Planes", _outputExternalAxisPlanes);
            writer.SetBoolean("Output External Joint Position", _outputExternalJointPosition);
            writer.SetBoolean("Output External Joint Positions", _outputExternalJointPositions);
            writer.SetBoolean("Output Program Time", _outputProgramTime);
            writer.SetBoolean("Output Error Messages", _outputErrorMessages);
            writer.SetBoolean("Output Posed Meshes", _outputMesh);
            return base.Write(writer);
        }

        /// <summary>
        /// Read our own fields. Needed for (de)serialization of the variable input parameters.
        /// </summary>
        /// <param name="reader"> Provides access to a subset of GH_Chunk methods used for reading archives. </param>
        /// <returns> True on success, false on failure. </returns>
        public override bool Read(GH_IReader reader)
        {
            _previewPath = reader.GetBoolean("Preview Path");
            _previewMesh = reader.GetBoolean("Preview Posed Meshes");
            _outputPath = reader.GetBoolean("Output Path");
            _outputMovement = reader.GetBoolean("Output Movement");
            _outputMovements = reader.GetBoolean("Output Movements");
            _outputRobotEndPlane = reader.GetBoolean("Output Robot End Plane");
            _outputRobotEndPlanes = reader.GetBoolean("Output Robot End Planes");
            _outputRobotJointPosition = reader.GetBoolean("Output Robot Joint Position");
            _outputRobotJointPositions = reader.GetBoolean("Output Robot Joint Positions");
            _outputConfigurationData = reader.GetBoolean("Output Configuration Data");
            _outputConfigurationDatas = reader.GetBoolean("Output Configuration Datas");
            _outputExternalAxisPlanes = reader.GetBoolean("Output External Axis Planes");
            _outputExternalJointPosition = reader.GetBoolean("Output External Joint Position");
            _outputExternalJointPositions = reader.GetBoolean("Output External Joint Positions");
            _outputProgramTime = reader.GetBoolean("Output Program Time");
            _outputErrorMessages = reader.GetBoolean("Output Error Messages");
            _outputMesh = reader.GetBoolean("Output Posed Meshes");

            // Update preview
            UpdatePathPreview();
            ExpirePreview(true);

            return base.Read(reader);
        }

        /// <summary>
        /// Adds or destroys the output parameter to the component.
        /// </summary>
        /// <param name="index"> The index number of the parameter that needs to be added. </param>
        private void AddOutputParameter(int index)
        {
            // Pick the parameter
            IGH_Param parameter = _variableOutputParameters[index];
            string name = _variableOutputParameters[index].NickName;

            // If the parameter already exist: remove it
            if (Params.Output.Any(x => IsOptionalParameter(x, parameter)))
            {
                Params.UnregisterOutputParameter(Params.Output.First(x => IsOptionalParameter(x, parameter)), true);
            }

            // Else remove the variable input parameter
            else
            {
                // The index where the parameter should be added
                int insertIndex = 0;

                // Check if other parameters are already added and correct the insert index
                for (int i = 0; i < index; i++)
                {
                    if (Params.Output.Any(x => IsOptionalParameter(x, _variableOutputParameters[i])))
                    {
                        insertIndex += 1;
                    }
                }

                // Register the input parameter
                Params.RegisterOutputParam(parameter, insertIndex);
            }

            // Expire solution and refresh parameters since they changed
            Params.OnParametersChanged();
            ExpireSolution(true);
        }

        /// <summary>
        /// Puts a freshly constructed instance (not yet in a document) into the same output and
        /// preview state as an instance that is being upgraded, so the upgrader can migrate wires
        /// onto the optional outputs. Registers the outputs without expiring the solution.
        /// </summary>
        /// <param name="outputNames"> The names of the outputs registered on the old instance. </param>
        /// <param name="previewPath"> The old instance's "Preview Path" setting. </param>
        /// <param name="previewMesh"> The old instance's "Preview Posed Meshes" setting. </param>
        internal void ConfigureForUpgrade(ICollection<string> outputNames, bool previewPath, bool previewMesh)
        {
            _previewPath = previewPath;
            _previewMesh = previewMesh;

            // Index 0 (Path) is always registered by RegisterOutputParams.
            for (int i = 1; i < _variableOutputParameters.Length; i++)
            {
                if (!outputNames.Contains(_variableOutputParameters[i].Name)) { continue; }

                int insertIndex = 0;
                for (int j = 0; j < i; j++)
                {
                    if (Params.Output.Any(x => IsOptionalParameter(x, _variableOutputParameters[j])))
                    {
                        insertIndex += 1;
                    }
                }

                Params.RegisterOutputParam(_variableOutputParameters[i], insertIndex);
            }

            _outputMovement = outputNames.Contains(_variableOutputParameters[1].Name);
            _outputMovements = outputNames.Contains(_variableOutputParameters[2].Name);
            _outputRobotEndPlane = outputNames.Contains(_variableOutputParameters[3].Name);
            _outputRobotEndPlanes = outputNames.Contains(_variableOutputParameters[4].Name);
            _outputRobotJointPosition = outputNames.Contains(_variableOutputParameters[5].Name);
            _outputRobotJointPositions = outputNames.Contains(_variableOutputParameters[6].Name);
            _outputConfigurationData = outputNames.Contains(_variableOutputParameters[7].Name);
            _outputConfigurationDatas = outputNames.Contains(_variableOutputParameters[8].Name);
            _outputExternalAxisPlanes = outputNames.Contains(_variableOutputParameters[9].Name);
            _outputExternalJointPosition = outputNames.Contains(_variableOutputParameters[10].Name);
            _outputExternalJointPositions = outputNames.Contains(_variableOutputParameters[11].Name);
            _outputProgramTime = outputNames.Contains(_variableOutputParameters[12].Name);
            _outputErrorMessages = outputNames.Contains(_variableOutputParameters[13].Name);
            _outputMesh = outputNames.Contains(_variableOutputParameters[14].Name);

            Params.OnParametersChanged();
            UpdatePathPreview();
        }
        #endregion

        #region variable input parameters
        /// <summary>
        /// This function will get called before an attempt is made to insert a parameter. 
        /// Since this method is potentially called on Canvas redraws, it must be fast.
        /// </summary>
        /// <param name="side"> Parameter side (input or output). </param>
        /// <param name="index"> Insertion index of parameter. Index=0 means the parameter will be in the topmost spot. </param>
        /// <returns> Return True if your component supports a variable parameter at the given location </returns>
        bool IGH_VariableParameterComponent.CanInsertParameter(GH_ParameterSide side, int index)
        {
            return false;
        }

        /// <summary>
        /// This function will get called before an attempt is made to insert a parameter. 
        /// Since this method is potentially called on Canvas redraws, it must be fast.
        /// </summary>
        /// <param name="side"> Parameter side (input or output). </param>
        /// <param name="index"> Insertion index of parameter. Index=0 means the parameter will be in the topmost spot. </param>
        /// <returns> Return True if your component supports a variable parameter at the given location. </returns>
        bool IGH_VariableParameterComponent.CanRemoveParameter(GH_ParameterSide side, int index)
        {
            return false;
        }

        /// <summary>
        /// This function will be called when a new parameter is about to be inserted. 
        /// You must provide a valid parameter or insertion will be skipped. 
        /// You do not, repeat not, need to insert the parameter yourself.
        /// </summary>
        /// <param name="side"> Parameter side (input or output). </param>
        /// <param name="index"> Insertion index of parameter. Index=0 means the parameter will be in the topmost spot. </param>
        /// <returns> A valid IGH_Param instance to be inserted. In our case a null value. </returns>
        IGH_Param IGH_VariableParameterComponent.CreateParameter(GH_ParameterSide side, int index)
        {
            return null;
        }

        /// <summary>
        /// This function will be called when a parameter is about to be removed. 
        /// You do not need to do anything, but this would be a good time to remove 
        /// any event handlers that might be attached to the parameter in question.
        /// </summary>
        /// <param name="side"> Parameter side (input or output). </param>
        /// <param name="index"> Insertion index of parameter. Index=0 means the parameter will be in the topmost spot. </param>
        /// <returns> Return True if the parameter in question can indeed be removed. Note, this is only in emergencies, 
        /// typically the CanRemoveParameter function should return false if the parameter in question is not removable. </returns>
        bool IGH_VariableParameterComponent.DestroyParameter(GH_ParameterSide side, int index)
        {
            return false;
        }

        /// <summary>
        /// This method will be called when a closely related set of variable parameter operations completes. 
        /// This would be a good time to ensure all Nicknames and parameter properties are correct. 
        /// This method will also be called upon IO operations such as Open, Paste, Undo and Redo.
        /// </summary>
        void IGH_VariableParameterComponent.VariableParameterMaintenance()
        {

        }
        #endregion

        #region custom preview method
        /// <summary>
        /// Gets the clipping box for all preview geometry drawn by this component and all associated parameters.
        /// </summary>
        public override BoundingBox ClippingBox
        {
            get { return GetBoundingBox(); }
        }

        /// <summary>
        /// Returns the bounding box for all preview geometry drawn by this component.
        /// </summary>
        /// <returns></returns>
        private BoundingBox GetBoundingBox()
        {
            BoundingBox result = new BoundingBox();

            // Get bouding box of all the output parameters
            for (int i = 0; i < Params.Output.Count; i++)
            {
                if (Params.Output[i] is IGH_PreviewObject previewObject)
                {
                    result.Union(previewObject.ClippingBox);
                }
            }

            // Add bounding box of custom preview
            if (_previewMesh)
            {
                for (int i = 0; i < _forwardKinematics.Count; i++)
                {
                    result.Union(_forwardKinematics[i].GetBoundingBox(false));
                }
            }

            return result;
        }

        /// <summary>
        /// This method displays the robot pose for the given axis values. 
        /// </summary>
        /// <param name="args"> Preview display arguments for IGH_PreviewObjects. </param>
        public override void DrawViewportMeshes(IGH_PreviewArgs args)
        {
            base.DrawViewportMeshes(args);

            if (_previewMesh)
            {
                for (int i = 0; i < _forwardKinematics.Count; i++)
                {
                    // Initiate the display color and transparancy of the mechanical unit mesh
                    DisplayMaterial displayMaterial;

                    // Set the display color and transparancy of the robot mesh
                    if (_forwardKinematics[i].IsInLimits == false)
                    {
                        displayMaterial = DisplaySettings.DisplayMaterialOutsideLimits;
                    }
                    else
                    {
                        displayMaterial = DisplaySettings.DisplayMaterialInLimits;
                    }

                    // Display internal axis meshes
                    for (int j = 0; j < _forwardKinematics[i].PosedRobotMeshes.Count; j++)
                    {
                        if (_forwardKinematics[i].PosedRobotMeshes[j] != null)
                        {
                            if (_forwardKinematics[i].PosedRobotMeshes[j].IsValid)
                            {
                                args.Display.DrawMeshShaded(_forwardKinematics[i].PosedRobotMeshes[j], displayMaterial);
                            }
                        }
                    }

                    // Display external axis meshes
                    for (int j = 0; j < _forwardKinematics[i].PosedExternalAxisMeshes.Count; j++)
                    {
                        for (int k = 0; k < _forwardKinematics[i].PosedExternalAxisMeshes[j].Count; k++)
                        {
                            if (_forwardKinematics[i].PosedExternalAxisMeshes[j][k] != null)
                            {
                                if (_forwardKinematics[i].PosedExternalAxisMeshes[j][k].IsValid)
                                {
                                    args.Display.DrawMeshShaded(_forwardKinematics[i].PosedExternalAxisMeshes[j][k], displayMaterial);
                                }
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Updates the path preview.
        /// </summary>
        /// <remarks>
        /// Does not call ExpirePreview. 
        /// </remarks>
        private void UpdatePathPreview()
        {
            IGH_Param param = Params.Output.Find(x => IsOptionalParameter(x, _variableOutputParameters[0]));

            if (param is IGH_PreviewObject previewObject)
            {
                previewObject.Hidden = !_previewPath;
            }
        }
        #endregion

        #region additional methods
        /// <summary>
        /// Transform the posed meshes rom the forward kinematics to a datatree
        /// </summary>
        /// <param name="iteration"> Iteration number of SolveInstance method. </param>
        /// <returns> The data tree structure with all the posed meshes. </returns>
        private GH_Structure<GH_Mesh> GetPosedMeshesDataTree(int iteration)
        {
            // Create data tree for output of alle posed meshes
            GH_Structure<GH_Mesh> meshes = new GH_Structure<GH_Mesh>();

            // Robot pose meshes
            List<Mesh> posedInternalAxisMeshes = _forwardKinematics[iteration].PosedRobotMeshes;

            // Data tree path
            GH_Path path = new GH_Path(new int[2] { iteration, 0 });

            // Save the posed meshes
            for (int i = 0; i < posedInternalAxisMeshes.Count; i++)
            {
                meshes.Append(new GH_Mesh(posedInternalAxisMeshes[i]), path);
            }

            // Extenal axis meshes
            List<List<Mesh>> posedExternalAxisMeshes = _forwardKinematics[iteration].PosedExternalAxisMeshes;

            // Loop over all the external axes
            for (int i = 0; i < posedExternalAxisMeshes.Count; i++)
            {
                // Data tree path
                path = new GH_Path(new int[2] { iteration, i + 1 });

                // Save the posed meshes
                for (int j = 0; j < posedExternalAxisMeshes[i].Count; j++)
                {
                    meshes.Append(new GH_Mesh(posedExternalAxisMeshes[i][j]), path);
                }
            }

            // Return the data tree stucture
            return meshes;
        }

        /// <summary>
        /// Computes a unique input hash based on robot, tool, base, external axes, and action parameters.
        /// </summary>
        /// <param name="actions">List of input actions</param>
        /// <param name="interpolations">Interpolation number</param>
        /// <param name="robot">Robot</param>
        /// <returns>Unique hash</returns>
        int CreateInputHash(List<Actions.IAction> actions, int interpolations, Robot robot)
        {
            // Ungroup actions
            IList<Actions.IAction> ungrouped = UngroupActions(actions);

            //Generate robot hash
            int hash = interpolations;
            hash = hash * 31 + robot.Name.GetHashCode();
            hash = hash * 31 + robot.Tool.Name.GetHashCode();
            hash = hash * 31 + robot.Tool.ToRAPID().GetHashCode();
            hash = hash * 31 + robot.BasePlane.GetHashCode();
            hash = hash * 31 + robot.MountingFrame.GetHashCode();

            foreach (Plane plane in robot.InternalAxisPlanes)
            {
                hash = hash * 31 + plane.GetHashCode();
            }

            foreach (Interval limit in robot.InternalAxisLimits)
            {
                hash = hash * 31 + limit.GetHashCode();
            }

            hash = hash * 31 + robot.ExternalAxes.Count.GetHashCode();

            foreach (IExternalAxis axis in robot.ExternalAxes)
            {
                hash = hash * 31 + axis.Name.GetHashCode();
                hash = hash * 31 + axis.AxisLimits.GetHashCode();
                hash = hash * 31 + axis.AxisPlane.GetHashCode();
                hash = hash * 31 + axis.AttachmentPlane.GetHashCode();
            }

            //Generate action hash
            foreach (Actions.IAction action in ungrouped)
            {
                // Everything in the action that changes the path or its timing: movement type,
                // speed, zone, time, tool, work object, ... (the target alone wasn't enough).
                hash = hash * 31 + HelperMethods.GetPathRelevantHash(action, robot);
            }
            return hash;
        }

        /// <summary>
        /// Returns a list with ungrouped actions. 
        /// </summary>
        /// <param name="actions"> The list with actions to ungroup. </param>
        /// <returns> A list of ungrouped actions. </returns>
        private IList<Actions.IAction> UngroupActions(IList<Actions.IAction> actions)
        {
            // Ungroup actions
            List<Actions.IAction> ungrouped = new List<Actions.IAction>() { };

            for (int i = 0; i < actions.Count; i++)
            {
                if (actions[i] is ActionGroup group)
                {
                    ungrouped.AddRange(group.Ungroup());
                }
                else
                {
                    ungrouped.Add(actions[i]);
                }
            }

            return ungrouped;
        }
        #endregion
    }
}
