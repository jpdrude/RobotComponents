// SPDX-License-Identifier: GPL-3.0-or-later
// This file is part of Robot Components (Modified)
// Original project: https://github.com/RobotComponents/RobotComponents
// Modified project: https://github.com/jpdrude/RobotComponents
//
// Copyright (c) 2018-2020 EDEK Uni Kassel
// Copyright (c) 2020-2024 Arjen Deetman
// Copyright (c) 2025-2026 EDEK Uni Kassel
//
// Original Authors:
//   - Gabriel Rumph (2018-2020)
//   - Benedikt Wannemacher (2018-2020)
//   - Arjen Deetman (2019-2024)
//
// Modified by:
//   - Jan Philipp Drude (2025-2026)
//
// For license details, see the LICENSE file in the project root.

// System Libs
using MathNet.Numerics;
using Microsoft.SqlServer.Server;
using Rhino.Render;
using RobotComponents.ABB.Actions.Declarations;
using RobotComponents.ABB.Actions.Dynamic;
using RobotComponents.ABB.Actions.Instructions;
// RobotComponents Libs
using RobotComponents.ABB.Definitions;
using RobotComponents.ABB.Enumerations;
using System;
using System.Collections.Generic;
using System.IO;

namespace RobotComponents.ABB.Actions
{
    /// <summary>
    /// Represents the RAPID Generator.
    /// </summary>
    /// <remarks>
    /// This is class is used to generate the RAPID module from a given set of actions.
    /// </remarks>
    public class RAPIDGenerator
    {
        #region fields
        private Robot _robot;

        // Dictionaries that collect all declarations that have a variable name defined
        private readonly Dictionary<string, SpeedData> _speedDatas = new Dictionary<string, SpeedData>();
        private readonly Dictionary<string, ConfigurationData> _configurationDatas = new Dictionary<string, ConfigurationData>();
        private readonly Dictionary<string, ZoneData> _zoneDatas = new Dictionary<string, ZoneData>();
        private readonly Dictionary<string, RobotTool> _robotTools = new Dictionary<string, RobotTool>();
        private readonly Dictionary<string, LoadData> _loadDatas = new Dictionary<string, LoadData>();
        private readonly Dictionary<string, WorkObject> _workObjects = new Dictionary<string, WorkObject>();
        private readonly Dictionary<string, TaskList> _taskLists = new Dictionary<string, TaskList>();
        private readonly Dictionary<string, IJointPosition> _jointPositions = new Dictionary<string, IJointPosition>();
        private readonly Dictionary<string, ITarget> _targets = new Dictionary<string, ITarget>();
        private readonly Dictionary<string, ISyncident> _syncidents = new Dictionary<string, ISyncident>();

        // Collections with different types of RAPID code lines
        private readonly List<string> _programDeclarations = new List<string>();
        private readonly List<string> _programDeclarationsLoadData = new List<string>();
        private readonly List<string> _programDeclarationsToolData = new List<string>();
        private readonly List<string> _programDeclarationsWorkObjectData = new List<string>();
        private readonly List<string> _programDeclarationsComments = new List<string>();
        private readonly List<string> _programDeclarationsCustom = new List<string>();
        private readonly List<string> _programDeclarationsMultiMove = new List<string>();
        private readonly List<string> _programInstructions = new List<string>();
        private readonly List<string> _programDeclarationsRoutineLocal = new List<string>();

        // The RAPID module
        private readonly List<string> _module = new List<string>();
        private bool _isSystemModule = false;
        private string _moduleName;
        private string _procedureName;
        private string _scope = "";

        // Data related to subordinate main module
        private List<string> _mainModule = null;
        private HashSet<string> _globalDeclarations = new HashSet<string>();

        //Additional RAPID routines
        private List<Routine> _additionalRoutines = new List<Routine>();
        private List<RAPIDGenerator> _additionalRoutineGenerators = new List<RAPIDGenerator>();

        // Checks
        private readonly List<string> _errorText = new List<string>();
        private readonly List<string> _remarksText = new List<string>();
        private bool _enforceAxisLimits = true;
        private bool _isFirstMovementMoveAbsJ;
        private bool _isSynchronized = false;
        private string _author = null;
        private ErrorHandling _errorHandling = ErrorHandling.NoErrorHandling;
        #endregion

        #region constructors
        /// <summary>
        /// Initializes an empty instance of the RAPID Generator class.
        /// </summary>
        public RAPIDGenerator()
        {
        }

        /// <summary>
        /// Initializes a new instance of the RAPID Generator class with a main routine.
        /// </summary>
        /// <param name="robot">
        /// The robot info wherefore the code should be created. May be <see langword="null"/> if
        /// the actions contain no movement instructions -- <see cref="CreateModule"/> throws if
        /// they do and no robot was provided.
        /// </param>
        public RAPIDGenerator(Robot robot)
        {
            _robot = robot?.Duplicate(); // Since we might swap tools and therefore change the robot tool we make a deep copy
            _moduleName = "MainModule";
            _procedureName = "main";
        }

        /// <summary>
        /// Initializes a new instance of the RAPID Generator class with custom names.
        /// </summary>
        /// <param name="robot">
        /// The robot info wherefore the code should be created. May be <see langword="null"/> if
        /// the actions contain no movement instructions -- <see cref="CreateModule"/> throws if
        /// they do and no robot was provided.
        /// </param>
        /// <param name="moduleName"> The name of the program module </param>
        /// <param name="routineName"> The name of the RAPID procedure </param>
        /// <param name="scope"> Specifies whether the RAPID procedure is declared as LOCAL. </param>
        /// <param name="mainModule"> Optionally provides a Main Module whose global declarations are skipped in helper modules.</param>
        /// <param name="additionalRoutines"> Optionally provides additional routines to be included in the RAPID module. </param>
        public RAPIDGenerator(Robot robot, string moduleName, string routineName, Scope scope = Scope.GLOBAL, List<string> mainModule = null, List<Routine> additionalRoutines = null, bool isSystemModule = false)
        {
            _robot = robot?.Duplicate(); // Since we might swap tools and therefore change the robot tool we make a deep copy
            _moduleName = moduleName;
            _procedureName = routineName;
            _additionalRoutines = additionalRoutines;
            _scope = scope != Scope.GLOBAL ? " " + scope.ToString() : "";
            _mainModule = mainModule;
            _isSystemModule = isSystemModule;
        }

        /// <summary>
        /// Initializes a new instance of the RAPID Generator class by duplicating an existing RAPID Generator instance.
        /// </summary>
        /// <param name="generator"> The RAPID Generator instance to duplicate. </param>
        public RAPIDGenerator(RAPIDGenerator generator)
        {
            _module = generator.Module.ConvertAll(line => line);
            _moduleName = generator.ModuleName;
            _procedureName = generator.ProcedureName;
            _robot = generator.Robot?.Duplicate();
            _isFirstMovementMoveAbsJ = generator.IsFirstMovementMoveAbsJ;
            _enforceAxisLimits = generator.EnforceAxisLimits;
            _errorHandling = generator.ErrorHandling;
            _scope = generator.RoutineScope;
            _mainModule = generator._mainModule;
            _additionalRoutines = generator._additionalRoutines;
            _isSystemModule = generator._isSystemModule;
        }

        /// <summary>
        /// Returns an exact duplicate of this RAPID Generator instance.
        /// </summary>
        /// <returns> 
        /// A deep copy of the RAPID Generator instance. 
        /// </returns>
        public RAPIDGenerator Duplicate()
        {
            return new RAPIDGenerator(this);
        }
        #endregion

        #region method
        /// <summary>
        /// Returns a string that represents the current object.
        /// </summary>
        /// <returns> 
        /// A string that represents the current object. 
        /// </returns>
        public override string ToString()
        {
            if (!IsValid)
            {
                return "Invalid RAPID Generator";
            }
            else
            {
                return "RAPID Generator";
            }
        }

        /// <summary>
        /// Returns the RAPID module.
        /// </summary>
        /// <param name="actions"> The list with robot actions wherefore the code will be created. </param>
        /// <param name="addTooldata"> Specifies if the tooldata should be added to the RAPID module. </param>
        /// <param name="addWobjdata"> Specifies if the wobjdata should be added to the RAPID module. </param>
        /// <param name="addLoaddata"> Specifies if the loaddata should be added to the RAPID module. </param>
        /// <returns> 
        /// The RAPID module as a list with code lines.
        /// </returns>
        public List<string> CreateModule(IList<IAction> actions, bool addTooldata = true, bool addWobjdata = true, bool addLoaddata = true)
        {
            // Reset the fields            
            _programDeclarations.Clear();
            _programDeclarationsToolData.Clear();
            _programDeclarationsLoadData.Clear();
            _programDeclarationsWorkObjectData.Clear();
            _programDeclarationsComments.Clear();
            _programDeclarationsCustom.Clear();
            _programDeclarationsMultiMove.Clear();
            _programInstructions.Clear();
            _programDeclarationsRoutineLocal.Clear();

            _configurationDatas.Clear();
            _speedDatas.Clear();
            _jointPositions.Clear();
            _targets.Clear();
            _zoneDatas.Clear();
            _robotTools.Clear();
            _loadDatas.Clear();
            _workObjects.Clear();
            _taskLists.Clear();
            _syncidents.Clear();

            _additionalRoutineGenerators.Clear();
            _globalDeclarations.Clear();

            _module.Clear();
            _errorText.Clear();
            _remarksText.Clear();
            _isSynchronized = false;
            _isFirstMovementMoveAbsJ = false;

            // Robot is optional (e.g. a declaration-only module has no need for one), but movement
            // instructions cannot be resolved to RAPID code without one (tool/workobject
            // declarations, robtargets, axis configuration, ...). Check this before touching
            // _robot at all below, rather than letting it surface later as a confusing
            // NullReferenceException. Additional routines are checked too, since a movement can be
            // hidden inside one with no movement at the top level.
            if (_robot == null)
            {
                bool hasMovement = ContainsMovement(actions);

                if (!hasMovement && _additionalRoutines != null)
                {
                    for (int i = 0; i < _additionalRoutines.Count && !hasMovement; i++)
                    {
                        hasMovement = ContainsMovement(_additionalRoutines[i].Actions);
                    }
                }

                if (hasMovement)
                {
                    throw new InvalidOperationException(
                        "Cannot generate RAPID code: the actions contain one or more movement instructions, " +
                        "but no Robot was provided to the RAPID Generator. Movement instructions cannot be " +
                        "resolved to RAPID code (tool/workobject declarations, robtargets, ...) without a Robot.");
                }
            }

            #region get data
            if (_robot != null)
            {
                _robot.Tool.ToRAPIDGenerator(this);
            }

            // Check if the first movement is an Absolute Joint Movement
            _isFirstMovementMoveAbsJ = CheckFirstMovement(actions);

            // Check optional main module for global declarations
            if (_mainModule != null)
                _globalDeclarations = GetMainModuleDeclarations(_mainModule);

            // Initial tool
            if (_robot != null)
            {
                _robot.Tool.ToRAPIDGenerator(this);
            }

            // Sync ID counter
            int syncID = 10;

            // Creates the code lines
            for (int i = 0; i != actions.Count; i++)
            {
                if (_isSynchronized == true && actions[i] is Movement movement)
                {
                    movement.SyncID = syncID;
                    actions[i].ToRAPIDGenerator(this);
                    movement.SyncID = -1;
                    syncID += 10;
                }
                else
                {
                    actions[i].ToRAPIDGenerator(this);
                }
            }

            //Creates the code lines for additional routines using helper RAPIDGenerator instances
            if (_additionalRoutines != null)
            {
                foreach (Routine routine in _additionalRoutines)
                {
                    RAPIDGenerator routineGenerator = this.Duplicate();
                    _additionalRoutineGenerators.Add(routineGenerator);

                    for (int i = 0; i < routine.Actions.Count; i++)
                    {
                        IAction action = routine.Actions[i];
                        if (_isSynchronized == true && action is Movement movement)
                        {
                            movement.SyncID = syncID;
                            movement.ToRAPIDGenerator(routineGenerator);
                            movement.SyncID = -1;
                            syncID += 10;
                        }
                        else
                        {
                            action.ToRAPIDGenerator(routineGenerator);
                        }
                    }
                }
            }

            // Collect errors from additional routine generators
            foreach (RAPIDGenerator routineGenerator in _additionalRoutineGenerators)
            {
                _errorText.AddRange(routineGenerator.ErrorText);
            }

            // Enforce axis limits: check every movement for axis violations and abort if any are found
            if (_enforceAxisLimits)
            {
                for (int i = 0; i != actions.Count; i++)
                {
                    if (actions[i] is Instructions.Movement movement && movement.Target is Declarations.JointTarget jt)
                    {
                        _errorText.AddRange(jt.CheckAxisLimits(_robot));
                    }
                }

                if (_errorText.Count > 0)
                {
                    return _module; // _module is still empty at this point
                }
            }
            #endregion

            #region write the module
            if (!_isSystemModule)
                _module.Add($"MODULE {_moduleName}");
            else
                _module.Add($"MODULE {_moduleName} (SYSMODULE)");
            _module.Add("    ");

            // Add comment lines for tracking which version of RC was used
            _module.Add("    " + $"! This RAPID code was generated with a modified version of RobotComponents v{VersionNumbering.CurrentVersion} (GPL v3)");
            _module.Add("    " + "! Visit www.github.com/RobotComponents for more information");
            _module.Add("    " + "! Visit www.github.com/jpdrude/RobotComponents for more information on the modified version");
            if (!string.IsNullOrEmpty(_author))
                _module.Add("    " + $"! Author: {_author}");
            _module.Add("    ");

            // Add the comments
            if (_programDeclarationsComments.Count != 0)
            {
                _module.AddRange(_programDeclarationsComments);
                _module.Add("    ");
            }

            // Add loaddata
            if (addLoaddata == true && _programDeclarationsLoadData.Count != 0)
            {
                _programDeclarationsLoadData.Sort();

                List<string> uniqueDecls = new List<string>();

                foreach (string decl in _programDeclarationsLoadData)
                    if (DeclarationIsUnique(decl))
                    {
                        AddUniqueIdentifier(decl);
                        uniqueDecls.Add(decl);
                    }

                if (uniqueDecls.Count != 0)
                {
                    _module.Add("    " + "! User defined loaddata");
                    _module.AddRange(uniqueDecls);
                    AddUniqueIdentifiers(uniqueDecls);
                    _module.Add("    ");
                }
            }

            // Add the tooldata
            if (addTooldata == true && _programDeclarationsToolData.Count != 0)
            {
                _programDeclarationsToolData.Sort();

                List<string> uniqueDecls = new List<string>();

                foreach (string decl in _programDeclarationsToolData)
                    if (DeclarationIsUnique(decl))
                    {
                        AddUniqueIdentifier(decl);
                        uniqueDecls.Add(decl);
                    }

                if (uniqueDecls.Count != 0)
                {
                    _module.Add("    " + "! User defined tooldata");
                    _module.AddRange(uniqueDecls);
                    AddUniqueIdentifiers(uniqueDecls);
                    _module.Add("    ");
                }
            }

            // Add the wobjdata
            if (addWobjdata == true && _programDeclarationsWorkObjectData.Count != 0)
            {
                _programDeclarationsWorkObjectData.Sort();

                List<string> uniqueDecls = new List<string>();

                foreach (string decl in _programDeclarationsWorkObjectData)
                    if (DeclarationIsUnique(decl))
                    {
                        AddUniqueIdentifier(decl);
                        uniqueDecls.Add(decl);
                    }

                if (uniqueDecls.Count != 0)
                {
                    _module.Add("    " + "! User defined wobjdata");
                    _module.AddRange(uniqueDecls);
                    AddUniqueIdentifiers(uniqueDecls);
                    _module.Add("    ");
                }
            }

            // Add the custom Code Lines
            if (_programDeclarationsCustom.Count != 0)
            {
                List<string> uniqueDecls = new List<string>();

                foreach (string decl in _programDeclarationsCustom)
                    if (DeclarationIsUnique(decl))
                    {
                        AddUniqueIdentifier(decl);
                        uniqueDecls.Add(decl);
                    }

                if (uniqueDecls.Count != 0)
                {
                    _module.Add("    " + "! User defined code lines");
                    _module.AddRange(uniqueDecls);
                    AddUniqueIdentifiers(uniqueDecls);
                    _module.Add("    ");
                }
            }

            // Add the multi move declarations
            if (_programDeclarationsMultiMove.Count != 0)
            {
                _programDeclarationsMultiMove.Sort();

                List<string> uniqueDecls = new List<string>();

                foreach (string decl in _programDeclarationsMultiMove)
                    if (DeclarationIsUnique(decl))
                    {
                        AddUniqueIdentifier(decl);
                        uniqueDecls.Add(decl);
                    }

                if (uniqueDecls.Count != 0)
                {
                    _module.Add("    " + "! Declarations for multi move programming");
                    _module.AddRange(uniqueDecls);
                    AddUniqueIdentifiers(uniqueDecls);
                    _module.Add("    ");
                }
            }

            // Add all other declarations
            if (_programDeclarations.Count != 0)
            {
                _programDeclarations.Sort();

                List<string> uniqueDecls = new List<string>();

                foreach (string decl in _programDeclarations)
                    if (DeclarationIsUnique(decl))
                    {
                        AddUniqueIdentifier(decl);
                        uniqueDecls.Add(decl);
                    }

                if (uniqueDecls.Count != 0)
                {
                    _module.Add("    " + "! Declarations generated by Robot Components");
                    _module.AddRange(uniqueDecls);
                    AddUniqueIdentifiers(uniqueDecls);
                    _module.Add("    ");
                }
            }

            // Add additional routine declarations
            if (_additionalRoutines != null && _additionalRoutines.Count != 0)
            {
                List<string> uniqueDecls = new List<string>();
                foreach (RAPIDGenerator routineGenerator in _additionalRoutineGenerators)
                {
                    List<string> routineUniques = new List<string>();

                    //Add all declarations from the additional routine generators
                    foreach (string decl in routineGenerator._programDeclarationsToolData)
                        if (DeclarationIsUnique(decl))
                            routineUniques.Add(decl);

                    foreach (string decl in routineGenerator._programDeclarationsLoadData)
                        if (DeclarationIsUnique(decl))
                            routineUniques.Add(decl);

                    foreach (string decl in routineGenerator._programDeclarationsWorkObjectData)
                        if (DeclarationIsUnique(decl))
                            routineUniques.Add(decl);

                    foreach (string decl in routineGenerator._programDeclarationsCustom)
                        if (DeclarationIsUnique(decl))
                            routineUniques.Add(decl);

                    foreach (string decl in routineGenerator._programDeclarationsMultiMove)
                        if (DeclarationIsUnique(decl))
                            routineUniques.Add(decl);

                    foreach (string decl in routineGenerator._programDeclarations)
                        if (DeclarationIsUnique(decl))
                            routineUniques.Add(decl);

                    // Keep the first declaration of each name only: the checks above compare against
                    // the declarations already in the module, not against each other, so the same
                    // declaration used twice in one routine (e.g. two Message Boxes) was written twice.
                    HashSet<string> routineNames = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
                    routineUniques.RemoveAll(decl =>
                    {
                        string name = GetDeclarationName(decl, out bool _);
                        return name != null && !routineNames.Add(name);
                    });

                    AddUniqueIdentifiers(routineUniques);

                    uniqueDecls.AddRange(routineUniques);
                }

                if (uniqueDecls.Count != 0)
                {
                    _module.Add("    " + "! Declarations generated in Additional Routines");
                    _module.AddRange(uniqueDecls);
                    _module.Add("    ");
                }
            }

            // Add the instructions — only emit the PROC block when there are instructions
            if (_programInstructions.Count != 0)
            {
                _module.Add("   " + $"{_scope} PROC {_procedureName}()");
                _module.AddRange(GetRoutineLocalDeclarations());
                _module.AddRange(_programInstructions);
                _module.AddRange(GetErrorHandlerCodeLines(_errorHandling));
                _module.Add("    " + "ENDPROC");
                _module.Add("    ");
            }

            //Add additional routines
            if (_additionalRoutines != null)
            {
                for (int i = 0; i < _additionalRoutines.Count; ++i)
                {
                    Routine routine = _additionalRoutines[i];
                    RAPIDGenerator routineGenerator = _additionalRoutineGenerators[i];

                    string scope = "";
                    if (routine.RoutineScope != Scope.GLOBAL)
                        scope = " " + routine.RoutineScope.ToString();

                    if (routine.Type == RoutineType.PROC)
                    {
                        if (routine.Arguments == null)
                        {
                            _module.Add("   " + $"{scope} PROC {routine.Name}()");
                        }
                        else
                        {
                            List<string> argValues = new List<string>();
                            foreach (RoutineArgument arg in routine.Arguments)
                            {
                                argValues.Add(arg.ToDeclString());
                            }

                            _module.Add("   " + $"{scope} PROC {routine.Name}({string.Join(", ", argValues)})");
                        }
                    }
                    else if (routine.Type == RoutineType.FUNC)
                    {
                        if (routine.Arguments == null)
                        {
                            _module.Add("   " + $"{scope} FUNC {routine.ReturnType} {routine.Name}()");
                        }
                        else
                        {
                            List<string> argValues = new List<string>();
                            foreach (RoutineArgument arg in routine.Arguments)
                            {
                                argValues.Add(arg.ToDeclString());
                            }

                            _module.Add("   " + $"{scope} FUNC {routine.ReturnType} {routine.Name}({string.Join(", ", argValues)})");
                        }
                    }
                    else if (routine.Type == RoutineType.TRAP)
                    {
                        _module.Add("   " + $"{scope} TRAP {routine.Name}");
                    }


                    _module.AddRange(routineGenerator.GetRoutineLocalDeclarations());
                    _module.AddRange(routineGenerator._programInstructions);

                    _module.Add("    " + $"END{routine.Type.ToString()}");
                    _module.Add("    ");
                }
            }

            // Close / end
            _module.Add("ENDMODULE");
            #endregion

            return _module;
        }

        /// <summary>
        /// Returns the routine-local declarations of this generator (without duplicates, in order of first use),
        /// followed by an empty line when there are any.
        /// </summary>
        private List<string> GetRoutineLocalDeclarations()
        {
            List<string> lines = new List<string>();

            foreach (string decl in _programDeclarationsRoutineLocal)
            {
                if (!lines.Contains(decl))
                    lines.Add(decl);
            }

            if (lines.Count != 0)
                lines.Add("    ");

            return lines;
        }

        /// <summary>
        /// Writes the RAPID module to a file.
        /// </summary>
        /// <param name="path"> The path. </param>
        /// <returns> 
        /// True on success, false on failure. 
        /// </returns>
        public bool WriteModuleToFile(string path)
        {
            try
            {
                using (StreamWriter writer = new StreamWriter($"{path}\\{_moduleName}.mod", false))
                {
                    for (int i = 0; i != _module.Count; i++)
                    {
                        writer.WriteLine(_module[i]);
                    }
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Returns the RAPID error handler code lines for the given error handling mode.
        /// </summary>
        /// <param name="errorHandling"> The error handling mode. </param>
        /// <returns>
        /// The error handler code lines to be added just before the ENDPROC.
        /// An empty list is returned when no error handling is requested.
        /// </returns>
        private static List<string> GetErrorHandlerCodeLines(ErrorHandling errorHandling)
        {
            List<string> lines = new List<string>();

            if (errorHandling == ErrorHandling.PauseOnError)
            {
                lines.Add("    ");
                lines.Add("   " + "     " + "ERROR");
                lines.Add("   " + "         " + "ErrWrite \\W, \"Task \" + GetTaskName() + \" stopped\", \"Task \" + GetTaskName() + \" ERRNO=\" + NumToStr(ERRNO,0) + \" @\" + CDate() + \" \" + CTime();");
                lines.Add("   " + "         " + "Stop;");
            }
            else if (errorHandling == ErrorHandling.SkipAllErrors)
            {
                lines.Add("    ");
                lines.Add("   " + "     " + "ERROR");
                lines.Add("   " + "        " + "TRYNEXT;");
            }

            return lines;
        }

        /// <summary>
        /// Checks whether the first movement type is an absolute joint movement.
        /// </summary>
        /// <remarks>
        /// If the no movements were defined the method returns true.
        /// </remarks>
        /// <param name="actions"> The list with actions to check. </param>
        /// <returns> 
        /// Specifies whether the first movement type is an absolute joint movement. 
        /// </returns>
        /// <summary>
        /// Checks whether the given actions contain a Movement instruction, including any nested
        /// inside an ActionGroup (recursively).
        /// </summary>
        /// <param name="actions"> The list with actions to check. </param>
        /// <returns> <see langword="true"/> if at least one Movement instruction was found. </returns>
        private static bool ContainsMovement(IList<IAction> actions)
        {
            for (int i = 0; i != actions.Count; i++)
            {
                if (actions[i] is Movement)
                {
                    return true;
                }
                else if (actions[i] is ActionGroup group && ContainsMovement(group.Ungroup()))
                {
                    return true;
                }
            }

            return false;
        }

        private bool CheckFirstMovement(IList<IAction> actions)
        {
            List<IAction> ungrouped = new List<IAction>() { };

            for (int i = 0; i != actions.Count; i++)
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

            for (int i = 0; i != ungrouped.Count; i++)
            {
                if (ungrouped[i] is Movement movement)
                {
                    if (movement.MovementType == MovementType.MoveAbsJ)
                    {
                        return true;
                    }
                    else
                    {
                        _remarksText.Add("The first movement is not set as an absolute joint movement.");
                        return false;
                    }
                }
            }

            return true;
        }

        /// <summary>
        /// Creates a collection of GLOBAL declararions from a mainModule.
        /// </summary>
        /// <param name="mainModule">Main Module as List of RAPID code lines.</param>
        /// <returns>HashSet of used global declaration names for quick lookup.</returns>
        private HashSet<string> GetMainModuleDeclarations(List<string> mainModule)
        {
            // Use case-insensitive set for RAPID identifiers
            HashSet<string> decl = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);

            foreach (string rawLine in mainModule)
            {
                if (string.IsNullOrWhiteSpace(rawLine))
                    continue;

                string line = rawLine.Trim();

                // Split on whitespace and remove empty entries (handles multiple spaces/tabs)
                string[] parts = line.Split(new char[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);

                if (parts.Length == 0)
                    continue;

                // Stop collecting when the first PROC is encountered (declarations section finished)
                if (parts[0].ToUpperInvariant() == "PROC")
                    break;


                // VAR / PERS / CONST declarations at module level
                string first = parts[0].ToUpperInvariant();
                if (first == "VAR" || first == "PERS" || first == "CONST")
                {
                    if (parts.Length >= 3)
                    {
                        string name = parts[2].Split(new char[] { '[', ';', ':', '=' })[0];
                        if (!string.IsNullOrEmpty(name))
                            decl.Add(name);
                    }
                }
            }

            return decl;
        }

        /// <summary>
        /// Adds unique declaration identifiers to the global declarations collection.
        /// </summary>
        /// <param name="codeLines"></param>
        private void AddUniqueIdentifiers(List<string> codeLines)
        {
            foreach (string line in codeLines)
            {
                bool isLocal; 
                string name = GetDeclarationName(line, out isLocal);
                if (name != null && !_globalDeclarations.Contains(name))
                {
                    _globalDeclarations.Add(name);
                }
            }
        }

        /// <summary>
        /// Adds a unique declaration identifier to the global declarations collection.
        /// </summary>
        /// <param name="line">Line of Code to extract and add declaration identifier.</param>
        private void AddUniqueIdentifier(string line)
        {
            bool isLocal;
            string name = GetDeclarationName(line, out isLocal);
            if (name != null && !_globalDeclarations.Contains(name))
            {
                _globalDeclarations.Add(name);
            }
        }

        /// <summary>
        /// Checks whether a declaration is unique or already defined in the MainModule.
        /// </summary>
        /// <param name="decl">Declaration code line.</param>
        /// <returns>True if Unique.</returns>
        private bool DeclarationIsUnique(string decl)
        {
            bool isLocal;
            string name = GetDeclarationName(decl, out isLocal);
            if (name == null) return true;

            // _globalDeclarations was created with case-insensitive comparer in GetMainModuleDeclarations
            return !_globalDeclarations.Contains(name);
        }

        /// <summary>
        /// Seperates the variable name from a declaration.
        /// </summary>
        /// <param name="codeLine">Code line to retreive name from.</param>
        /// <returns> Declaration name string.</returns>
        private string GetDeclarationName(string codeLine, out bool isLocal)
        {
            isLocal = false;

            if (string.IsNullOrWhiteSpace(codeLine))
                return null;

            string line = codeLine.Trim();
            string[] parts = line.Split(new char[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length == 0) return null;

            string first = parts[0].ToUpperInvariant();

            if (first == "LOCAL")
            {
                isLocal = true;

                // LOCAL VAR|PERS|CONST <type> <name>: the name is the second token after the
                // keyword. (Taking the first token after the keyword returned the data type, so
                // e.g. LOCAL VAR btnRes a; and LOCAL VAR btnRes b; were treated as the same name.)
                if (parts.Length >= 4)
                {
                    string keyword = parts[1].ToUpperInvariant();
                    if (keyword == "VAR" || keyword == "PERS" || keyword == "CONST")
                    {
                        string candidate = parts[3].Split(new char[] { '[', ';', ':', '=' })[0];
                        if (!string.IsNullOrEmpty(candidate))
                            return candidate;
                    }
                }

                return null;
            }

            if (first == "VAR" || first == "PERS" || first == "CONST")
            {
                if (parts.Length >= 3)
                    return parts[2].Split(new char[] { '[', ';', ':', '=' })[0];
            }

            return null;
        }
        #endregion

        #region properties
        /// <summary>
        /// Gets a value indicating whether or not the object is valid.
        /// </summary>
        public bool IsValid
        {
            get
            {
                if (_robot == null) { return false; }
                if (_robot.IsValid == false) { return false; }
                return true;
            }
        }

        /// <summary>
        /// Gets or sets the Robot. 
        /// </summary>
        public Robot Robot
        {
            get { return _robot; }
            set { _robot = value; }
        }

        /// <summary>
        /// Gets wether the module is a system module.
        /// </summary>
        public bool IsSystemModule
        {
            get { return _isSystemModule; }
        }

        /// <summary>
        /// Gets or sets the name of the RAPID module.
        /// </summary>
        public string ModuleName
        {
            get { return _moduleName; }
            set { _moduleName = value; }
        }

        /// <summary>
        /// Gets or sets the name of the RAPID procedure.
        /// </summary>
        public string ProcedureName
        {
            get { return _procedureName; }
            set { _procedureName = value; }
        }

        /// <summary>
        /// Gets or sets the RAPID procedure scope.
        /// </summary>
        public string RoutineScope
        {
            get { return _scope; }
            set { _scope = value; }
        }

        /// <summary>
        /// Gets the RAPID module as a list with code lines.
        /// </summary>
        public List<string> Module
        {
            get { return _module; }
        }

        /// <summary>
        /// Gets the global RAPID declarations provided in an optional MainModule.
        /// </summary>
        public HashSet<string> GlobalDeclarations
        {
            get { return _globalDeclarations; }
        }

        /// <summary>
        /// Gets the collected error messages.
        /// </summary>
        public List<string> ErrorText
        {
            get { return _errorText; }
        }

        /// <summary>
        /// Gets the collected remarks messages.
        /// </summary>
        public List<string> RemarksText
        {
            get{ return _remarksText; }
        }

        /// <summary>
        /// Gets or sets the script author name written as a comment at the top of the module.
        /// When null or empty no author comment is emitted.
        /// </summary>
        public string Author
        {
            get { return _author; }
            set { _author = value; }
        }

        /// <summary>
        /// Gets or sets a value indicating whether axis limit violations and other
        /// errors detected during target conversion should prevent RAPID module generation.
        /// When true (default), CreateModule returns an empty module and populates ErrorText
        /// if any errors are detected. When false, errors are reported in ErrorText as
        /// warnings but code generation proceeds.
        /// </summary>
        public bool EnforceAxisLimits
        {
            get { return _enforceAxisLimits; }
            set { _enforceAxisLimits = value; }
        }

        /// <summary>
        /// Gets or sets the error handling mode that defines whether and how an ERROR
        /// handler is added to the end of the generated procedure.
        /// </summary>
        public ErrorHandling ErrorHandling
        {
            get { return _errorHandling; }
            set { _errorHandling = value; }
        }

        /// <summary>
        /// Gets a value indicating whether or not the first movement is an Absolute Joint Movement.
        /// </summary>
        public bool IsFirstMovementMoveAbsJ
        {
            get { return _isFirstMovementMoveAbsJ; }
        }

        /// <summary>
        /// Gets or sets a value indicating whether or not the movements are synchronized. 
        /// </summary>
        /// <remarks>
        /// Value is set inside the SyncMoveOn and SyncMoveOff instructions.
        /// </remarks>
        public bool IsSynchronized
        {
            get { return _isSynchronized; }
            internal set { _isSynchronized = value; }
        }

        /// <summary>
        /// Gets the collection with unique Configuration Datas used to create the RAPID program module. 
        /// </summary>
        public Dictionary<string, ConfigurationData> ConfigurationDatas
        {
            get { return _configurationDatas; }
        }

        /// <summary>
        /// Gets the collection with unique Speed Datas used to create the RAPID program module. 
        /// </summary>
        public Dictionary<string, SpeedData> SpeedDatas
        {
            get { return _speedDatas; }
        }

        /// <summary>
        /// Gets the collection with unique Zone Datas used to create the RAPID program module. 
        /// </summary>
        public Dictionary<string, ZoneData> ZoneDatas
        {
            get { return _zoneDatas; }
        }

        /// <summary>
        /// Gets the collection with unique Joint Positions used to create the RAPID program module. 
        /// </summary>
        public Dictionary<string, IJointPosition> JointPositions
        {
            get { return _jointPositions; }
        }

        /// <summary>
        /// Gets the collection with unique Targets used to create the RAPID program module. 
        /// </summary>
        public Dictionary<string, ITarget> Targets
        {
            get { return _targets; }
        }

        /// <summary>
        /// Gets the collection with unique Robot Tools used to create the RAPID program module. 
        /// </summary>
        public Dictionary<string, RobotTool> RobotTools
        {
            get { return _robotTools; }
        }

        /// <summary>
        /// Gets the collection with unique Load Datas used to create the RAPID program module. 
        /// </summary>
        public Dictionary<string, LoadData> LoadDatas
        {
            get { return _loadDatas; }
        }

        /// <summary>
        /// Gets the collection with unique Work Objects used to create the RAPID program module. 
        /// </summary>
        public Dictionary<string, WorkObject> WorkObjects
        {
            get { return _workObjects; }
        }

        /// <summary>
        /// Gets the collection with unique Task Lists used to create the RAPID program module. 
        /// </summary>
        public Dictionary<string, TaskList> TaskLists
        {
            get { return _taskLists; }
        }

        /// <summary>
        /// Gets the collection with unique syncidents used to create the RAPID program module. 
        /// </summary>
        public Dictionary<string, ISyncident> Syncidents
        {
            get { return _syncidents; }
        }

        /// <summary>
        /// Gets the program declarations as list with RAPID code lines.
        /// </summary>
        public List<string> ProgramDeclarations
        {
            get { return _programDeclarations; }
        }

        /// <summary>
        /// Gets the program declarations commments as list with RAPID code lines.
        /// </summary>
        public List<string> ProgramDeclarationComments
        {
            get { return _programDeclarationsComments; }
        }

        /// <summary>
        /// Gets the program declarations custom code lines as list with RAPID code lines.
        /// </summary>
        public List<string> ProgramDeclarationCustomCodeLines
        {
            get { return _programDeclarationsCustom; }
        }

        /// <summary>
        /// Gets the program declarations for multi move programming as a list with RAPID code lines.
        /// </summary>
        public List<string> ProgramDeclarationsMultiMove
        {
            get { return _programDeclarationsMultiMove; }
        }

        /// <summary>
        /// Gets the RAPID tooldata code lines as list with RAPID code lines.
        /// </summary>
        public List<string> ProgramDeclarationsToolData
        {
            get { return _programDeclarationsToolData; }
        }

        /// <summary>
        /// Gets the RAPID loaddata code lines as list with RAPID code lines.
        /// </summary>
        public List<string> ProgramDeclarationsLoadData
        {
            get { return _programDeclarationsLoadData; }
        }

        /// <summary>
        /// Gets the RAPID wobjdata code lines as list with RAPID code lines.
        /// </summary>
        public List<string> ProgramDeclarationsWorkObjectData
        {
            get { return _programDeclarationsWorkObjectData; }
        }

        /// <summary>
        /// Gets the declarations that are written inside the routine that uses them (directly below the routine header).
        /// </summary>
        public List<string> ProgramDeclarationsRoutineLocal
        {
            get { return _programDeclarationsRoutineLocal; }
        }

        /// <summary>
        /// Gets the program instructions as a list with RAPID code lines.
        /// </summary>
        public List<string> ProgramInstructions
        {
            get { return _programInstructions; }
        }
        #endregion
    }
}