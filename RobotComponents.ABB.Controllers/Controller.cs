// SPDX-License-Identifier: GPL-3.0-or-later
// This file is part of Robot Components (Modified)
// Original project: https://github.com/RobotComponents/RobotComponents
// Modified project: https://github.com/jpdrude/RobotComponents
//
// Copyright (c) 2022-2024 Arjen Deetman
// Copyright (c) 2025-2026 EDEK Uni Kassel
//
// Original Authors:
//   - Arjen Deetman (2022-2024)
//
// Modified by:
//   - Jan Philipp Drude (2025-2026)
//
// For license details, see the LICENSE file in the project root.

// System Libs
using ABB.Robotics.Controllers;
using ABB.Robotics.Controllers.Discovery;
using ABB.Robotics.Controllers.MotionDomain;
using Grasshopper;
using Grasshopper.Kernel.Data;
// Rhino Libs
using Rhino.Geometry;
using RobotComponents.ABB.Actions.Declarations;
// Robot Components Libs
using RobotComponents.ABB.Utils;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ConfigurationDomainNS = ABB.Robotics.Controllers.ConfigurationDomain;
// ABB Libs
using ControllersNS = ABB.Robotics.Controllers;
using IOSystemDomainNS = ABB.Robotics.Controllers.IOSystemDomain;
using RapidDomainNS = ABB.Robotics.Controllers.RapidDomain;
using CfgType = ABB.Robotics.Controllers.ConfigurationDomain.Type;

namespace RobotComponents.ABB.Controllers
{
    /// <summary>
    /// Represents the Controller class. 
    /// </summary>
    /// <remarks>
    /// This class is a wrapper around the ABB Controller class
    /// </remarks>
    public class Controller
    {
        #region fields
        private static List<Controller> _controllers = new List<Controller>();

        private ControllersNS.Controller _controller;
        private ControllersNS.UserInfo _userInfo = ControllersNS.UserInfo.DefaultUser;
        private readonly List<string> _logger = new List<string>();

        private List<RapidDomainNS.Task> _tasks = new List<RapidDomainNS.Task>();

        private readonly Dictionary<string, RobotJointPosition> _robotJointPositions = new Dictionary<string, RobotJointPosition>();
        private readonly Dictionary<string, double[]> _externalJointPositions = new Dictionary<string, double[]>();
        private readonly Dictionary<string, Plane> _robotToolPlanes = new Dictionary<string, Plane>();
        private readonly Dictionary<string, Plane> _externalAxisPlanes = new Dictionary<string, Plane>();

        private readonly Dictionary<string, JointTarget> _jointTargets = new Dictionary<string, JointTarget>();
        private readonly Dictionary<string, RobotTarget> _robotTargets = new Dictionary<string, RobotTarget>();

        private List<MechanicalUnit> _mechanicalUnits = new List<MechanicalUnit>();
        private readonly List<MechanicalUnit> _robots = new List<MechanicalUnit>();
        private readonly List<MechanicalUnit> _externalAxes = new List<MechanicalUnit>();

        private readonly Dictionary<string, List<MechanicalUnit>> _mechanicalUnitsPerTask = new Dictionary<string, List<MechanicalUnit>>();
        private readonly Dictionary<string, List<MechanicalUnit>> _robotsPerTask = new Dictionary<string, List<MechanicalUnit>>();
        private readonly Dictionary<string, List<MechanicalUnit>> _externalAxesPerTask = new Dictionary<string, List<MechanicalUnit>>();

        private readonly List<Signal> _analogInputs = new List<Signal>();
        private readonly List<Signal> _analogOutputs = new List<Signal>();
        private readonly List<Signal> _digitalInputs = new List<Signal>();
        private readonly List<Signal> _digitalOutputs = new List<Signal>();
        private readonly List<Signal> _groupInputs = new List<Signal>();
        private readonly List<Signal> _groupOutputs = new List<Signal>();

        private bool _isEmpty = true;
        private bool _isInitialized = false;

        private static readonly string _remoteDirectory = Path.Combine("Robot Components", "temp");
        private static readonly string _remoteAdditionalDirectory = Path.Combine("Robot Components", "Additional Modules");
        private static readonly string _localDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Robot Components", "temp");
        private static readonly string _localAdditionalDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Robot Components", "tempAdd");
        #endregion

        #region constructors
        /// <summary>
        /// Empty constructor.
        /// </summary>
        public Controller()
        {
            _controller = null;
            _isEmpty = true;
        }

        /// <summary>
        /// Constructs a Controller instance from an ABB Controller Info instance. 
        /// </summary>
        /// <param name="controllerInfo"> The ABB Controller Info instance. </param>
        public Controller(ControllersNS.ControllerInfo controllerInfo)
        {
            _controller = ControllersNS.Controller.Connect(controllerInfo, ControllersNS.ConnectionType.Standalone);
            _isEmpty = false;

            Initiliaze();
        }

        /// <summary>
        /// Constructs a Controller instance from an ABB Controller Info instance. 
        /// </summary>
        /// <remarks>
        /// Only used for scanning the network with controllers. 
        /// </remarks>
        /// <param name="controllerInfo"> The ABB Controller Info instance. </param>
        /// <param name="initialize"> Defines if the field should be initialized. </param>
        private Controller(ControllersNS.ControllerInfo controllerInfo, bool initialize)
        {
            _controller = ControllersNS.Controller.Connect(controllerInfo, ControllersNS.ConnectionType.Standalone);
            _isEmpty = false;

            if (initialize == true)
            {
                Initiliaze();
            }
        }
        #endregion

        #region static methods
        /// <summary>
        /// Returns a list with ABB Controllers that are found in the network. 
        /// </summary>
        /// <remarks> 
        /// These controllers are not initialized. Call Initialize first if you want to use these controllers. 
        /// </remarks>
        /// <returns> 
        /// A list with controlers. 
        /// </returns>
        public static List<Controller> GetControllers()
        {
            NetworkScanner scanner = new NetworkScanner();
            scanner.Scan();

            _controllers.Clear();
            _controllers = scanner.GetControllers().ToList().ConvertAll(item => new Controller(item, false));

            return _controllers;
        }
        #endregion

        #region methods
        /// <summary>
        /// Returns a string that represents the current object.
        /// </summary>
        /// <returns> 
        /// A string that represents the current object. 
        /// </returns>
        public override string ToString()
        {
            if (_controller == null)
            {
                return "Empty Controller";
            }
            else if (_controller.IsVirtual == true)
            {
                return "Virtual controller (" + _controller.SystemName + ")";
            }
            else
            {
                return "Physical controller (" + _controller.SystemName + ")";
            }
        }

        /// <summary>
        /// Initializes the fields of this Controller instance. 
        /// </summary>
        public void Initiliaze()
        {
            if (_isEmpty == true)
            {
                _isInitialized = false;
                Log("Could not initialize the controller instance: There is no ABB controller defined.");
                return;
            }

            #region mechanical units
            _mechanicalUnits = _controller.MotionSystem.MechanicalUnits.ToList();
            _tasks = _controller.Rapid.GetTasks().ToList();

            for (int i = 0; i < _tasks.Count; i++)
            {
                _mechanicalUnitsPerTask.Add(_tasks[i].Name, new List<MechanicalUnit>());
                _robotsPerTask.Add(_tasks[i].Name, new List<MechanicalUnit>());
                _externalAxesPerTask.Add(_tasks[i].Name, new List<MechanicalUnit>());

                if (_tasks[i].Motion == true)
                {
                    _jointTargets.Add(_tasks[i].Name, new JointTarget(new RobotJointPosition(), new ExternalJointPosition()));
                    _robotTargets.Add(_tasks[i].Name, new RobotTarget(Plane.Unset));
                }
            }

            for (int i = 0; i < _mechanicalUnits.Count; i++)
            {
                if (_mechanicalUnits[i].Type == MechanicalUnitType.TcpRobot)
                {
                    _robots.Add(_mechanicalUnits[i]);
                    _robotJointPositions.Add(_mechanicalUnits[i].Name, new RobotJointPosition());
                    _robotToolPlanes.Add(_mechanicalUnits[i].Name, Plane.Unset);
                    _mechanicalUnitsPerTask[_mechanicalUnits[i].Task.Name].Add(_mechanicalUnits[i]);
                    _robotsPerTask[_mechanicalUnits[i].Task.Name].Add(_mechanicalUnits[i]);
                }
                else if (_mechanicalUnits[i].Type == MechanicalUnitType.SingleAxis | _mechanicalUnits[i].Type == MechanicalUnitType.MultiAxes)
                {
                    _externalAxes.Add(_mechanicalUnits[i]);
                    _externalJointPositions.Add(_mechanicalUnits[i].Name, Enumerable.Repeat(9e9, _mechanicalUnits[i].NumberOfAxes).ToArray());
                    _externalAxisPlanes.Add(_mechanicalUnits[i].Name, Plane.Unset);
                    _mechanicalUnitsPerTask[_mechanicalUnits[i].Task.Name].Add(_mechanicalUnits[i]);
                    _externalAxesPerTask[_mechanicalUnits[i].Task.Name].Add(_mechanicalUnits[i]);
                }
            }
            #endregion

            #region signals
            _analogInputs.AddRange(GetAnalogInputs());
            _analogOutputs.AddRange(GetAnalogOutputs());
            _digitalInputs.AddRange(GetDigitalInputs());
            _digitalOutputs.AddRange(GetDigitalOutputs());
            _groupInputs.AddRange(GetGroupInputs());
            _groupOutputs.AddRange(GetGroupOutputs());
            #endregion

            SetDefaultUser();

            _isInitialized = true;
        }

        /// <summary>
        /// Clears all fields except the log. 
        /// </summary>
        public void Clear()
        {
            _isInitialized = false;

            _tasks.Clear();

            _robotJointPositions.Clear();
            _externalJointPositions.Clear();
            _robotToolPlanes.Clear();
            _externalAxisPlanes.Clear();

            _jointTargets.Clear();
            _robotTargets.Clear();

            _mechanicalUnits.Clear();
            _robots.Clear();
            _externalAxes.Clear();

            _mechanicalUnitsPerTask.Clear();
            _robotsPerTask.Clear();
            _externalAxesPerTask.Clear();

            _analogInputs.ConvertAll(item => item.Dispose());
            _analogOutputs.ConvertAll(item => item.Dispose());
            _digitalInputs.ConvertAll(item => item.Dispose());
            _digitalOutputs.ConvertAll(item => item.Dispose());
            _groupOutputs.ConvertAll(item => item.Dispose());
            _groupInputs.ConvertAll(item => item.Dispose());

            _analogInputs.Clear();
            _analogOutputs.Clear();
            _digitalInputs.Clear();
            _digitalOutputs.Clear();
            _groupInputs.Clear();
            _groupOutputs.Clear();

            Log("Cleared the fields and properties of the controller.");
        }

        /// <summary>
        /// Writes a message to the logger. 
        /// </summary>
        /// <param name="msg"> The message to write to the logger. </param>
        private void Log(string msg)
        {
            _logger.Insert(0, $"{DateTime.Now}: {msg}");
        }

        /// <summary>
        /// Resets the logger.
        /// </summary>
        public void ResetLogger()
        {
            _logger.Clear();
        }

        /// <summary>
        /// Logon to the set user. 
        /// </summary>
        /// <returns> 
        /// True on success, false on failure. 
        /// </returns>
        public bool Logon()
        {
            if (_isEmpty == true)
            {
                Log("Could not logon: The controller is empty.");
                return false;
            }

            try
            {
                _controller.Logon(_userInfo);
                Log($"Logged in with username {_userInfo.Name}.");
                return true;
            }

            catch (Exception e)
            {
                Log($"Could not logon with username {_userInfo.Name}: {e.Message}.");
                return false;
            }
        }

        /// <summary>
        /// Logs off the current user.
        /// </summary>
        /// <returns> 
        /// True on success, false on failure. 
        /// </returns>
        public bool Logoff()
        {
            if (_isEmpty == true)
            {
                Log("Could not logoff: The controller is empty.");
                return false;
            }

            try
            {
                _controller.Logoff();
                Log("Logged out.");
                return true;
            }

            catch (Exception e)
            {
                Log($"Could not logoff: {e.Message}.");
                return false;
            }
        }

        /// <summary>
        /// Disposes the current controller object inside this instance.
        /// </summary>
        /// <returns> 
        /// True on success, false on failure. 
        /// </returns>
        public bool Dispose()
        {
            if (_isEmpty == true)
            {
                Log($"Could not dispose the controller object: The controller is empty.");
                return false;
            }

            try
            {
                if (_controller.Connected == true)
                {
                    _controller.Logoff();
                }

                _controller.Dispose();
                _controller = null;
                _isEmpty = true;

                return true;
            }

            catch (Exception e)
            {
                Log($"Could not dispose the controller object: {e.Message}.");
                return false;
            }
        }

        /// <summary>
        /// Returns the robot base frames.
        /// </summary>
        /// <returns> 
        /// A dictionary with as key the name of the robot and as value the base frame. 
        /// </returns>
        public Dictionary<string, Plane> GetRobotBaseFrames()
        {
            Dictionary<string, Plane> result = new Dictionary<string, Plane>();

            if (_isEmpty == true)
            {
                Log($"Could not get the robot base frames: The controller is empty.");
                return result;
            }

            ConfigurationDomainNS.TypeCollection types = _controller.Configuration.Domains["MOC"].Types;
            ConfigurationDomainNS.Type type = _controller.Configuration.Domains["MOC"].Types[types.IndexOf("ROBOT")];

            for (int i = 0; i < _robots.Count; i++)
            {
                ConfigurationDomainNS.Instance instance = type.GetInstance(_robots[i].Name);

                string name = (string)instance.GetAttribute("name");

                double x = Convert.ToDouble(instance.GetAttribute("base_frame_pos_x").ToString()) * 1000;
                double y = Convert.ToDouble(instance.GetAttribute("base_frame_pos_y").ToString()) * 1000;
                double z = Convert.ToDouble(instance.GetAttribute("base_frame_pos_z").ToString()) * 1000;

                double a = Convert.ToDouble(instance.GetAttribute("base_frame_orient_u0").ToString());
                double b = Convert.ToDouble(instance.GetAttribute("base_frame_orient_u1").ToString());
                double c = Convert.ToDouble(instance.GetAttribute("base_frame_orient_u2").ToString());
                double d = Convert.ToDouble(instance.GetAttribute("base_frame_orient_u3").ToString());

                Plane plane = HelperMethods.QuaternionToPlane(x, y, z, a, b, c, d);

                result.Add(name, plane);
            }

            return result;
        }

        /// <summary>
        /// Returns the current robot tool planes.
        /// </summary>
        /// <returns> 
        /// A dictionary with as key the name of the robot and as value the current tool planes. 
        /// </returns>
        public Dictionary<string, Plane> GetRobotToolPlanes(int system)
        {
            if (_isEmpty == true)
            {
                Log($"Could not get the robot tool planes: The controller is empty.");
                return _robotToolPlanes;
            }

            CoordinateSystemType coordinateSystem = (CoordinateSystemType)system;

            for (int i = 0; i < _robots.Count; i++)
            {
                RapidDomainNS.RobTarget robTarget = _robots[i].GetPosition(coordinateSystem);

                _robotToolPlanes[_robots[i].Name] = HelperMethods.QuaternionToPlane(
                    robTarget.Trans.X,
                    robTarget.Trans.Y,
                    robTarget.Trans.Z,
                    robTarget.Rot.Q1,
                    robTarget.Rot.Q2,
                    robTarget.Rot.Q3,
                    robTarget.Rot.Q4);
            }

            return _robotToolPlanes;
        }

        /// <summary>
        /// Returns the current external axis planes.
        /// </summary>
        /// <returns> 
        /// A dictionary with as key the name of the external axis and as value the current plane.
        /// </returns>
        public Dictionary<string, Plane> GetExternalAxisPlanes(int system)
        {
            if (_isEmpty == true)
            {
                Log($"Could not get the external axis planes: The controller is empty.");
                return _externalAxisPlanes;
            }

            CoordinateSystemType coordinateSystem = (CoordinateSystemType)system;

            for (int i = 0; i < _externalAxes.Count; i++)
            {
                // Try catch is implemented here since it is not possible to check if 
                // the mechanical unit is active. If the mechanical unit is not active, 
                // reading the position will result in an error. 
                try
                {
                    RapidDomainNS.RobTarget robTarget = _externalAxes[i].GetPosition(coordinateSystem);

                    Plane plane = HelperMethods.QuaternionToPlane(
                        robTarget.Trans.X,
                        robTarget.Trans.Y,
                        robTarget.Trans.Z,
                        robTarget.Rot.Q1,
                        robTarget.Rot.Q2,
                        robTarget.Rot.Q3,
                        robTarget.Rot.Q4);

                    _externalAxisPlanes[_externalAxes[i].Name] = plane;
                }
                catch
                {
                    // Mechanical unit is not active? 
                    _externalAxisPlanes[_externalAxes[i].Name] = Plane.Unset;
                }
            }

            return _externalAxisPlanes;
        }

        /// <summary>
        /// Returns the current robot joint positions.
        /// </summary>
        /// <returns> 
        /// A dictionary with as key the name of the robot and as value the current robot joint position. 
        /// </returns>
        public Dictionary<string, RobotJointPosition> GetRobotJointPositions()
        {
            if (_isEmpty == true)
            {
                Log($"Could not get the robot joint positions: The controller is empty.");
                return _robotJointPositions;
            }

            for (int i = 0; i < _robots.Count; i++)
            {
                RapidDomainNS.JointTarget jointTarget = _robots[i].GetPosition();

                _robotJointPositions[_robots[i].Name][0] = jointTarget.RobAx.Rax_1;
                _robotJointPositions[_robots[i].Name][1] = jointTarget.RobAx.Rax_2;
                _robotJointPositions[_robots[i].Name][2] = jointTarget.RobAx.Rax_3;
                _robotJointPositions[_robots[i].Name][3] = jointTarget.RobAx.Rax_4;
                _robotJointPositions[_robots[i].Name][4] = jointTarget.RobAx.Rax_5;
                _robotJointPositions[_robots[i].Name][5] = jointTarget.RobAx.Rax_6;
            }

            return _robotJointPositions;
        }

        /// <summary>
        /// Returns the current external joint positions.
        /// </summary>
        /// <returns> 
        /// A dictionary with as key the name of the external axis and as value the current external joint position. 
        /// </returns>
        public Dictionary<string, double[]> GetExternalJointPositions()
        {
            if (_isEmpty == true)
            {
                Log($"Could not get the external joint positions: The controller is empty.");
                return _externalJointPositions;
            }

            for (int i = 0; i < _externalAxes.Count; i++)
            {
                RapidDomainNS.JointTarget jointTarget = _externalAxes[i].GetPosition();

                for (int j = 0; j < _externalAxes[i].NumberOfAxes; j++)
                {
                    switch (j)
                    {
                        case 0: _externalJointPositions[_externalAxes[i].Name][j] = jointTarget.ExtAx.Eax_a < 9e8 ? jointTarget.ExtAx.Eax_a : _externalJointPositions[_externalAxes[i].Name][j]; break;
                        case 1: _externalJointPositions[_externalAxes[i].Name][j] = jointTarget.ExtAx.Eax_b < 9e8 ? jointTarget.ExtAx.Eax_b : _externalJointPositions[_externalAxes[i].Name][j]; break;
                        case 2: _externalJointPositions[_externalAxes[i].Name][j] = jointTarget.ExtAx.Eax_c < 9e8 ? jointTarget.ExtAx.Eax_c : _externalJointPositions[_externalAxes[i].Name][j]; break;
                        case 3: _externalJointPositions[_externalAxes[i].Name][j] = jointTarget.ExtAx.Eax_d < 9e8 ? jointTarget.ExtAx.Eax_d : _externalJointPositions[_externalAxes[i].Name][j]; break;
                        case 4: _externalJointPositions[_externalAxes[i].Name][j] = jointTarget.ExtAx.Eax_e < 9e8 ? jointTarget.ExtAx.Eax_e : _externalJointPositions[_externalAxes[i].Name][j]; break;
                        case 5: _externalJointPositions[_externalAxes[i].Name][j] = jointTarget.ExtAx.Eax_f < 9e8 ? jointTarget.ExtAx.Eax_f : _externalJointPositions[_externalAxes[i].Name][j]; break;

                        default: throw new IndexOutOfRangeException();
                    }
                }
            }

            return _externalJointPositions;
        }

        /// <summary>
        /// Returns the current joint targets. 
        /// </summary>
        /// <returns> 
        /// A dictionary with as key the name of the task and as value the current joint target.
        /// </returns>
        public Dictionary<string, JointTarget> GetJointTargets()
        {
            if (_isEmpty == true)
            {
                Log($"Could not get the joint targets: The controller is empty.");
                return _jointTargets;
            }

            for (int i = 0; i < _tasks.Count; i++)
            {
                if (_tasks[i].Motion == true)
                {
                    RapidDomainNS.JointTarget jointTarget = _tasks[i].GetJointTarget();

                    _jointTargets[_tasks[i].Name].RobotJointPosition[0] = jointTarget.RobAx.Rax_1;
                    _jointTargets[_tasks[i].Name].RobotJointPosition[1] = jointTarget.RobAx.Rax_2;
                    _jointTargets[_tasks[i].Name].RobotJointPosition[2] = jointTarget.RobAx.Rax_3;
                    _jointTargets[_tasks[i].Name].RobotJointPosition[3] = jointTarget.RobAx.Rax_4;
                    _jointTargets[_tasks[i].Name].RobotJointPosition[4] = jointTarget.RobAx.Rax_5;
                    _jointTargets[_tasks[i].Name].RobotJointPosition[5] = jointTarget.RobAx.Rax_6;

                    _jointTargets[_tasks[i].Name].ExternalJointPosition[0] = jointTarget.ExtAx.Eax_a < 9e8 ? jointTarget.ExtAx.Eax_a : _jointTargets[_tasks[i].Name].ExternalJointPosition[0];
                    _jointTargets[_tasks[i].Name].ExternalJointPosition[1] = jointTarget.ExtAx.Eax_b < 9e8 ? jointTarget.ExtAx.Eax_b : _jointTargets[_tasks[i].Name].ExternalJointPosition[1];
                    _jointTargets[_tasks[i].Name].ExternalJointPosition[2] = jointTarget.ExtAx.Eax_c < 9e8 ? jointTarget.ExtAx.Eax_c : _jointTargets[_tasks[i].Name].ExternalJointPosition[2];
                    _jointTargets[_tasks[i].Name].ExternalJointPosition[3] = jointTarget.ExtAx.Eax_d < 9e8 ? jointTarget.ExtAx.Eax_d : _jointTargets[_tasks[i].Name].ExternalJointPosition[3];
                    _jointTargets[_tasks[i].Name].ExternalJointPosition[4] = jointTarget.ExtAx.Eax_e < 9e8 ? jointTarget.ExtAx.Eax_e : _jointTargets[_tasks[i].Name].ExternalJointPosition[4];
                    _jointTargets[_tasks[i].Name].ExternalJointPosition[5] = jointTarget.ExtAx.Eax_f < 9e8 ? jointTarget.ExtAx.Eax_f : _jointTargets[_tasks[i].Name].ExternalJointPosition[5];
                }
            }

            return _jointTargets;
        }

        /// <summary>
        /// Returns the current robot targets. 
        /// </summary>
        /// <returns> 
        /// A dictionary with as key the name of the task and as value the current robot target.
        /// </returns>
        public Dictionary<string, RobotTarget> GetRobotTargets()
        {
            if (_isEmpty == true)
            {
                Log($"Could not get the robot targets: The controller is empty.");
                return _robotTargets;
            }

            for (int i = 0; i < _tasks.Count; i++)
            {
                if (_tasks[i].Motion == true)
                {
                    RapidDomainNS.RobTarget robotTarget = _tasks[i].GetRobTarget();

                    _robotTargets[_tasks[i].Name].Plane = HelperMethods.QuaternionToPlane(
                        robotTarget.Trans.X,
                        robotTarget.Trans.Y,
                        robotTarget.Trans.Z,
                        robotTarget.Rot.Q1,
                        robotTarget.Rot.Q2,
                        robotTarget.Rot.Q3,
                        robotTarget.Rot.Q4);

                    _robotTargets[_tasks[i].Name].ConfigurationData.Cf1 = robotTarget.Robconf.Cf1;
                    _robotTargets[_tasks[i].Name].ConfigurationData.Cf4 = robotTarget.Robconf.Cf4;
                    _robotTargets[_tasks[i].Name].ConfigurationData.Cf6 = robotTarget.Robconf.Cf6;
                    _robotTargets[_tasks[i].Name].ConfigurationData.Cfx = robotTarget.Robconf.Cfx;

                    _robotTargets[_tasks[i].Name].ExternalJointPosition[0] = robotTarget.Extax.Eax_a < 9e8 ? robotTarget.Extax.Eax_a : _robotTargets[_tasks[i].Name].ExternalJointPosition[0];
                    _robotTargets[_tasks[i].Name].ExternalJointPosition[1] = robotTarget.Extax.Eax_b < 9e8 ? robotTarget.Extax.Eax_b : _robotTargets[_tasks[i].Name].ExternalJointPosition[1];
                    _robotTargets[_tasks[i].Name].ExternalJointPosition[2] = robotTarget.Extax.Eax_c < 9e8 ? robotTarget.Extax.Eax_c : _robotTargets[_tasks[i].Name].ExternalJointPosition[2];
                    _robotTargets[_tasks[i].Name].ExternalJointPosition[3] = robotTarget.Extax.Eax_d < 9e8 ? robotTarget.Extax.Eax_d : _robotTargets[_tasks[i].Name].ExternalJointPosition[3];
                    _robotTargets[_tasks[i].Name].ExternalJointPosition[4] = robotTarget.Extax.Eax_e < 9e8 ? robotTarget.Extax.Eax_e : _robotTargets[_tasks[i].Name].ExternalJointPosition[4];
                    _robotTargets[_tasks[i].Name].ExternalJointPosition[5] = robotTarget.Extax.Eax_f < 9e8 ? robotTarget.Extax.Eax_f : _robotTargets[_tasks[i].Name].ExternalJointPosition[5];
                }
            }

            return _robotTargets;
        }

        /// <summary>
        /// Returns the analog output signals. 
        /// </summary>
        /// <returns> 
        /// A list with analog output signals. 
        /// </returns>
        private List<Signal> GetAnalogOutputs()
        {
            if (_isEmpty == true)
            {
                Log($"Could not get the analog outputs: The controller is empty.");
                return new List<Signal>();
            }

            IOSystemDomainNS.SignalCollection signals = _controller.IOSystem.GetSignals(filter: IOSystemDomainNS.IOFilterTypes.Output | IOSystemDomainNS.IOFilterTypes.Analog);
            List<Signal> result = new List<Signal>();

            for (int i = 0; i < signals.Count; i++)
            {
                result.Add(new Signal(signals[i], _controller));
            }

            return result;
        }

        /// <summary>
        /// Returns the digital output signals. 
        /// </summary>
        /// <returns> 
        /// A list with digital output signals. 
        /// </returns>
        private List<Signal> GetDigitalOutputs()
        {
            if (_isEmpty == true)
            {
                Log($"Could not get the digital outputs: The controller is empty.");
                return new List<Signal>();
            }

            IOSystemDomainNS.SignalCollection signals = _controller.IOSystem.GetSignals(filter: IOSystemDomainNS.IOFilterTypes.Output | IOSystemDomainNS.IOFilterTypes.Digital);
            List<Signal> result = new List<Signal>();

            for (int i = 0; i < signals.Count; i++)
            {
                result.Add(new Signal(signals[i], _controller));
            }

            return result;
        }

        /// <summary>
        /// Returns the group output signals. 
        /// </summary>
        /// <returns> 
        /// A list with group output signals. 
        /// </returns>
        private List<Signal> GetGroupOutputs()
        {
            if (_isEmpty == true)
            {
                Log($"Could not get the group outputs: The controller is empty.");
                return new List<Signal>();
            }

            IOSystemDomainNS.SignalCollection signals = _controller.IOSystem.GetSignals(filter: IOSystemDomainNS.IOFilterTypes.Output | IOSystemDomainNS.IOFilterTypes.Group);
            List<Signal> result = new List<Signal>();

            for (int i = 0; i < signals.Count; i++)
            {
                result.Add(new Signal(signals[i], _controller));
            }

            return result;
        }

        /// <summary>
        /// Returns the analog inputs. 
        /// </summary>
        /// <returns> 
        /// A list with analog inputs. 
        /// </returns>
        private List<Signal> GetAnalogInputs()
        {
            if (_isEmpty == true)
            {
                Log($"Could not get the analog inputs: The controller is empty.");
                return new List<Signal>();
            }

            IOSystemDomainNS.SignalCollection signals = _controller.IOSystem.GetSignals(filter: IOSystemDomainNS.IOFilterTypes.Input | IOSystemDomainNS.IOFilterTypes.Analog);
            List<Signal> result = new List<Signal>();

            for (int i = 0; i < signals.Count; i++)
            {
                result.Add(new Signal(signals[i], _controller));
            }

            return result;
        }

        /// <summary>
        /// Returns the digital inputs.
        /// </summary>
        /// <returns> 
        /// A list with digital inputs. 
        /// </returns>
        private List<Signal> GetDigitalInputs()
        {
            if (_isEmpty == true)
            {
                Log($"Could not get the digital inputs: The controller is empty.");
                return new List<Signal>();
            }

            IOSystemDomainNS.SignalCollection signals = _controller.IOSystem.GetSignals(filter: IOSystemDomainNS.IOFilterTypes.Input | IOSystemDomainNS.IOFilterTypes.Digital);
            List<Signal> result = new List<Signal>();

            for (int i = 0; i < signals.Count; i++)
            {
                result.Add(new Signal(signals[i], _controller));
            }

            return result;
        }

        /// <summary>
        /// Returns the group inputs. 
        /// </summary>
        /// <returns> 
        /// A list with group inputs. 
        /// </returns>
        private List<Signal> GetGroupInputs()
        {
            if (_isEmpty == true)
            {
                Log($"Could not get the group inputs: The controller is empty.");
                return new List<Signal>();
            }

            IOSystemDomainNS.SignalCollection signals = _controller.IOSystem.GetSignals(filter: IOSystemDomainNS.IOFilterTypes.Input | IOSystemDomainNS.IOFilterTypes.Group);
            List<Signal> result = new List<Signal>();

            for (int i = 0; i < signals.Count; i++)
            {
                result.Add(new Signal(signals[i], _controller));
            }

            return result;
        }

        /// <summary>
        /// Sets the uner name and password. 
        /// </summary>
        /// <param name="name"> The user name. </param>
        /// <param name="password"> The password. </param>
        public void SetUserInfo(string name, string password = "")
        {
            if (_isEmpty == true)
            {
                Log("Could not set the user info: The controller is empty.");
                return;
            }

            try
            {
                _userInfo = new ControllersNS.UserInfo(name, password);
                Log($"User info set to {_userInfo.Name}.");
            }
            catch (Exception e)
            {
                Log($"Could not set the user info: {e.Message}.");
            }
        }

        /// <summary>
        /// Sets the default user info. 
        /// </summary>
        public void SetDefaultUser()
        {
            if (_isEmpty == true)
            {
                Log("Could not set the default user: The controller is empty.");
                return;
            }

            _userInfo = ControllersNS.UserInfo.DefaultUser;
            Log("User info set to DefaultUser.");
        }

        /// <summary>
        /// Returns the analog input signal from the controller. 
        /// </summary>
        /// <param name="name"> The name of the signal. </param>
        /// <param name="index"> The index number of the signal. The index is -1 if no signal was found. </param>
        /// <returns> 
        /// The analog input signal. Returns an empty signal if no signal was found. 
        /// </returns>
        public Signal GetAnalogInput(string name, out int index)
        {
            if (_isEmpty == true)
            {
                index = -1;
                Log($"Could not get the signal {name}: The controller is empty.");
                return new Signal();
            }

            index = _analogInputs.FindIndex(item => item.Name == name);

            if (index == -1)
            {
                Log($"Could not get the signal {name}: Signal not found.");
                return new Signal();
            }
            else
            {
                return _analogInputs[index];
            }
        }

        /// <summary>
        /// Returns the analog output signal from the controller. 
        /// </summary>
        /// <param name="name"> The name of the signal. </param>
        /// <param name="index"> The index number of the signal. The index is -1 if no signal was found. </param>
        /// <returns> 
        /// The analog output signal. Returns an empty signal if no signal was found. 
        /// </returns>
        public Signal GetAnalogOutput(string name, out int index)
        {
            if (_isEmpty == true)
            {
                index = -1;
                Log($"Could not get the signal {name}: The controller is empty.");
                return new Signal();
            }

            index = _analogOutputs.FindIndex(item => item.Name == name);

            if (index == -1)
            {
                Log($"Could not get the signal {name}: Signal not found.");
                return new Signal();
            }
            else
            {
                return _analogOutputs[index];
            }
        }

        /// <summary>
        /// Returns the digital input signal from the controller. 
        /// </summary>
        /// <param name="name"> The name of the signal. </param>
        /// <param name="index"> The index number of the signal. The index is -1 if no signal was found. </param>
        /// <returns> 
        /// The digital input signal. Returns an empty signal if no signal was found. 
        /// </returns>
        public Signal GetDigitalInput(string name, out int index)
        {
            if (_isEmpty == true)
            {
                index = -1;
                Log($"Could not get the signal {name}: The controller is empty.");
                return new Signal();
            }

            index = _digitalInputs.FindIndex(item => item.Name == name);

            if (index == -1)
            {
                Log($"Could not get the signal {name}: Signal not found.");
                return new Signal();
            }
            else
            {
                return _digitalInputs[index];
            }
        }

        /// <summary>
        /// Returns the digital output signal from the controller. 
        /// </summary>
        /// <param name="name"> The name of the signal. </param>
        /// <param name="index"> The index number of the signal. The index is -1 if no signal was found. </param>
        /// <returns> 
        /// The digital output signal. Returns an empty signal if no signal was found. 
        /// </returns>
        public Signal GetDigitalOutput(string name, out int index)
        {
            if (_isEmpty == true)
            {
                index = -1;
                Log($"Could not get the signal {name}: The controller is empty.");
                return new Signal();
            }

            index = _digitalOutputs.FindIndex(item => item.Name == name);

            if (index == -1)
            {
                Log($"Could not get the signal {name}: Signal not found.");
                return new Signal();
            }
            else
            {
                return _digitalOutputs[index];
            }
        }

        /// <summary>
        /// Returns the group input signal from the controller. 
        /// </summary>
        /// <param name="name"> The name of the signal. </param>
        /// <param name="index"> The index number of the signal. The index is -1 if no signal was found. </param>
        /// <returns> 
        /// The group input signal. Returns an empty signal if no signal was found. 
        /// </returns>
        public Signal GetGroupInput(string name, out int index)
        {
            if (_isEmpty == true)
            {
                index = -1;
                Log($"Could not get the signal {name}: The controller is empty.");
                return new Signal();
            }

            index = _groupInputs.FindIndex(item => item.Name == name);

            if (index == -1)
            {
                Log($"Could not get the signal {name}: Signal not found.");
                return new Signal();
            }
            else
            {
                return _groupInputs[index];
            }
        }

        /// <summary>
        /// Returns the group output signal from the controller. 
        /// </summary>
        /// <param name="name"> The name of the signal. </param>
        /// <param name="index"> The index number of the signal. The index is -1 if no signal was found. </param>
        /// <returns> 
        /// The group output signal. Returns an empty signal if no signal was found. 
        /// </returns>
        public Signal GetGroupOutput(string name, out int index)
        {
            if (_isEmpty == true)
            {
                index = -1;
                Log($"Could not get the signal {name}: The controller is empty.");
                return new Signal();
            }

            index = _groupOutputs.FindIndex(item => item.Name == name);

            if (index == -1)
            {
                Log($"Could not get the signal {name}: Signal not found.");
                return new Signal();
            }
            else
            {
                return _groupOutputs[index];
            }
        }

        /// <summary>
        /// Picks a task from the controller
        /// </summary>
        /// <param name="taskName"> The name of the task. </param>
        /// <param name="task"> The picked task. </param>
        /// <returns> True on success, false on failure. </returns>
        private bool TryPickTask(string taskName, out RapidDomainNS.Task task)
        {
            try
            {
                task = _controller.Rapid.GetTask(taskName);
                return true;
            }
            catch
            {
                task = null;
                return false;
            }
        }

        /// <summary>
        /// Uploads a module to the controller.
        /// </summary>
        /// <param name="taskName"> The task to upload to. </param>
        /// <param name="module"> The module to upload. </param>
        /// <param name="status"> The status message. </param>
        /// <param name="warnings">
        /// Non-fatal warnings about the upload. Populated when <paramref name="module"/> is a
        /// system module (see <see cref="UploadSystemModule"/>); otherwise empty.
        /// </param>
        /// <param name="systemModuleToAllTasks">
        /// Only relevant when <paramref name="module"/> is a system module: if true, loads it
        /// onto every task on the controller instead of just <paramref name="taskName"/>. Ignored
        /// for a regular (non-system) module, which always loads onto <paramref name="taskName"/>
        /// only.
        /// </param>
        /// <returns>
        /// True on success, false on failure.
        /// </returns>
        public bool UploadModule(string taskName, List<string> module, out string status, out List<string> warnings, bool systemModuleToAllTasks = false)
        {
            status = "Started the upload of the RAPID module.";
            Log(status);
            string moduleName = "";
            warnings = new List<string>();

            #region checks
            if (_isEmpty == true)
            {
                status = "Could not upload the module: The controller is empty.";
                Log(status);
                return false;
            }

            if (TryPickTask(taskName, out RapidDomainNS.Task task) == false)
            {
                status = "Could not pick the task from the controller: The task name is invalid.";
                Log(status);
                return false;
            }

            if (task.ExecutionStatus == RapidDomainNS.TaskExecutionStatus.Running)
            {
                status = "Could not upload the module: The task is still running.";
                Log(status);
                return false;
            }
            
            if (module.Count < 2)
            {
                status = "Could not upload the module: No module defined.";
                Log(status);
                return false;
            }
                
            if (!module[0].StartsWith("MODULE "))
            {
                status = "Could not upload the module: The provided module is invalid. Provide a module that starts with MODULE.";
                Log(status);
                return false;
            }

            //Check System Module!
            if (module[0].Contains("SYSMODULE"))
            {
                status = "Module is System Module. Passing on to UploadSystem Module Method.";
                // Load into the same single task that was already picked for this upload, unless
                // the caller explicitly asked to load onto every task instead -- see
                // UploadSystemModule's own remarks for why "every task, unconditionally" used to
                // be the only available behavior for a system module, and no longer is.
                string systemModuleTask = systemModuleToAllTasks ? null : taskName;
                return UploadSystemModule(module, out status, out warnings, systemModuleTask);
            }

            if (!module[module.Count - 1].Equals("ENDMODULE"))
            {
                status = "Could not upload the module: The provided module is invalid. Provide a module that ends with ENDMODULE.";
                Log(status);
                return false;
            }
            status = "Retreiving Module name from module content.";
            Log(status);
            moduleName = module[0].Substring(7).Trim();
            moduleName = moduleName.Split(' ')[0];

            // Validate module name to prevent path traversal (OWASP A03, issue #36)
            if (!HelperMethods.IsValidRapidIdentifier(moduleName))
            {
                status = "Could not upload the module: The module name is not a valid RAPID identifier.";
                Log(status);
                return false;
            }

            moduleName += ".MOD";

            status = $"Module name retreived: {moduleName}";
            #endregion

            #region write temporary file to local directory
            try
            {
                if (!Directory.Exists(_localDirectory))
                {
                    Directory.CreateDirectory(_localDirectory);

                    status = $"Created the local temporary directory: {_localDirectory}";
                    Log(status);
                }
            }
            catch
            {
                status = $"Could not create the local temporary directory: {_localDirectory}";
                Log(status);
                return false;
            }

            //Delete all files in the local directory before writing new ones.
            foreach (string file in Directory.GetFiles(_localDirectory))
            {
                try
                {
                    File.Delete(file);
                }
                catch (Exception ex)
                {
                    status = $"Could not delete file {file} from the local directory: {ex.Message}";
                    Log(status);
                    return false;
                }
            }

            string filePathLocal = Path.Combine(_localDirectory, moduleName);

            if (!HelperMethods.IsPathWithinDirectory(_localDirectory, filePathLocal))
            {
                status = "Could not upload the module: The resolved file path escapes the target directory.";
                Log(status);
                return false;
            }

            try
            {
                using (StreamWriter writer = new StreamWriter(filePathLocal, false))
                {
                    for (int i = 0; i < module.Count; i++)
                    {
                        writer.WriteLine(module[i]);
                    }
                }

                status = "Wrote the module to the local temporary directory.";
                Log(status);
            }
            catch (Exception ex)
            {
                status = $"Could not write the module to the local temporary directory: {ex.Message}";
                Log(status);
                return false;
            }
            #endregion

            #region put local directory on controller
            try
            {
                _controller.AuthenticationSystem.DemandGrant(ControllersNS.Grant.WriteFtp);
                status = "Acquired the WriteFTP grant.";
                Log(status);
            }
            catch (Exception e)
            {
                status = $"Could not acquire the WriteFTP grant for the current user: {e.Message}";
                Log(status);
                return false;
            }
            bool isPut = PutDirectoryOnController(_localDirectory, _remoteDirectory, out status);
            Log(status);

            if (!isPut)
            {
                return false;
            }
            #endregion

            #region load module from directory
            using (ControllersNS.Mastership master = ControllersNS.Mastership.Request(_controller))
            {
                try
                {
                    _controller.AuthenticationSystem.DemandGrant(ControllersNS.Grant.LoadRapidProgram);
                    status = "Acquired the LoadRapidProgram grant.";
                    Log(status);
                }
                catch (Exception e)
                {
                    status = $"Could not acquire the LoadRapidProgram grant: {e.Message}.";
                    Log(status);
                    return false;
                }

                try
                {
                    // Load the new program from the drive
                    string filePathRemote = Path.Combine(_remoteDirectory, moduleName);

                    if (!HelperMethods.IsPathWithinDirectory(_remoteDirectory, filePathRemote))
                    {
                        status = "Could not upload the module: The resolved remote file path escapes the target directory.";
                        Log(status);
                        return false;
                    }

                    task.LoadModuleFromFile(filePathRemote, RapidDomainNS.RapidLoadMode.Replace);

                    status = "Loaded the module from the filesystem of the controller to the controller task.";
                    Log(status);
                }
                catch (Exception e)
                {
                    status = $"Could not load the module from the filesystem of the controller to the controller task: {e.Message}.";
                    Log(status);
                    return false;
                }
                finally
                {
                    master.Release();
                }
            }
            #endregion

            status = "Uploaded the RAPID module.";
            Log(status);

            return true;
        }

        /// <summary>
        /// Uploads an additional module to the controller's storage.
        /// </summary>
        /// <param name="taskName"> The task to upload to. </param>
        /// <param name="modules"> The modules to upload. </param>
        /// <param name="status"> The status message. </param>
        /// <param name="warnings">
        /// Non-fatal warnings about the upload, collected across every branch of
        /// <paramref name="modules"/> that is a system module (see <see cref="UploadSystemModule"/>).
        /// Empty if none of the branches are system modules.
        /// </param>
        /// <param name="loadToTask"> If true, the module will be loaded to the task after upload. </param>
        /// <param name="systemModulesToAllTasks">
        /// If true, any branch of <paramref name="modules"/> that is a system module is loaded
        /// into every available task instead of just <paramref name="taskName"/> -- see
        /// <see cref="UploadSystemModule"/>. Regular (non-system) branches always go to
        /// <paramref name="taskName"/> only, regardless of this flag.
        /// </param>
        /// <returns>
        /// True on success, false on failure.
        /// </returns>
        public bool UploadHelperModules(string taskName, DataTree<string> modules, out string status, out List<string> warnings, bool loadToTask = false, bool systemModulesToAllTasks = false)
        {
            List<string> remotefilePaths = new List<string>();
            warnings = new List<string>();

            status = "Started the upload of an additional RAPID module.";
            Log(status);

            #region checks
            if (_isEmpty == true)
            {
                status = "Could not upload the module: The controller is empty.";
                Log(status);
                return false;
            }

            if (TryPickTask(taskName, out RapidDomainNS.Task task) == false)
            {
                status = "Could not pick the task from the controller: The task name is invalid.";
                Log(status);
                return false;
            }

            if (task.ExecutionStatus == RapidDomainNS.TaskExecutionStatus.Running)
            {
                status = "Could not upload the module: The task is still running.";
                Log(status);
                return false;
            }

            if (modules.BranchCount == 0)
            {
                status = "Could not upload modules: No module defined.";
                Log(status);
                return false;
            }
            #endregion

            #region write temporary files to local directory
            try
            {
                if (!Directory.Exists(_localAdditionalDirectory))
                {
                    Directory.CreateDirectory(_localAdditionalDirectory);

                    status = $"Created the local temporary directory: {_localAdditionalDirectory}";
                    Log(status);
                }
            }
            catch
            {
                status = $"Could not create the local temporary directory: {_localAdditionalDirectory}";
                Log(status);
                return false;
            }

            //Delete all files in the local additional directory before writing new ones.
            foreach (string file in Directory.GetFiles(_localAdditionalDirectory))
            {
                try
                {
                    File.Delete(file);
                }
                catch (Exception ex)
                {
                    status = $"Could not delete file {file} from the local additional directory: {ex.Message}";
                    Log(status);
                    return false;
                }
            }

            //Iterating over modules to create files
            foreach (GH_Path path in modules.Paths)
            {
                List<string> module = modules.Branch(path);

                status = $"Attempting to write module in branch {path}";
                Log(status);

                if (module.Count < 2)
                {
                    status = $"Could not upload the module: Branch {path} is empty or too short to be a valid module.";
                    Log(status);
                    return false;
                }

                if (!module[0].StartsWith("MODULE "))
                {
                    status = $"Could not upload the module: Branch {path} does not start with MODULE.";
                    Log(status);
                    return false;
                }

                // Redirect system modules to the appropriate handler. Defaults to the same single
                // task as every other branch here; systemModulesToAllTasks opts into the previous,
                // only-available "every task" behavior instead.
                if (module[0].Contains("SYSMODULE"))
                {
                    status = $"Branch {path} is a system module. Passing on to UploadSystemModule.";
                    Log(status);
                    string systemModuleTask = systemModulesToAllTasks ? null : taskName;
                    if (!UploadSystemModule(module, out status, out List<string> branchWarnings, systemModuleTask))
                    {
                        return false;
                    }
                    warnings.AddRange(branchWarnings);
                    continue;
                }

                if (!module[module.Count - 1].Equals("ENDMODULE"))
                {
                    status = $"Could not upload the module: Branch {path} does not end with ENDMODULE.";
                    Log(status);
                    return false;
                }

                status = "Retreiving Module name from module content.";
                Log(status);
                string moduleName = module[0].Substring(7).Trim();
                moduleName = moduleName.Split(' ')[0];

                // Validate module name to prevent path traversal (OWASP A03, issue #36)
                if (!HelperMethods.IsValidRapidIdentifier(moduleName))
                {
                    status = "Could not upload the module: The module name is not a valid RAPID identifier.";
                    Log(status);
                    return false;
                }

                moduleName += ".MOD";
                status = $"Module name retreived: {moduleName}";

                string filePathLocal = Path.Combine(_localAdditionalDirectory, moduleName);

                if (!HelperMethods.IsPathWithinDirectory(_localAdditionalDirectory, filePathLocal))
                {
                    status = "Could not upload the module: The resolved file path escapes the target directory.";
                    Log(status);
                    return false;
                }

                string remoteFilePath = Path.Combine(_remoteAdditionalDirectory, moduleName);

                if (!HelperMethods.IsPathWithinDirectory(_remoteAdditionalDirectory, remoteFilePath))
                {
                    status = "Could not upload the module: The resolved remote file path escapes the target directory.";
                    Log(status);
                    return false;
                }

                remotefilePaths.Add(remoteFilePath);

                try
                {
                    using (StreamWriter writer = new StreamWriter(filePathLocal, false))
                    {
                        for (int i = 0; i < module.Count; i++)
                        {
                            writer.WriteLine(module[i]);
                        }
                    }

                    status = "Wrote the module to the local temporary directory.";
                    Log(status);
                }
                catch (Exception ex)
                {
                    status = $"Could not write the module to the local temporary directory: {ex.Message}";
                    Log(status);
                    return false;
                }
            }
            #endregion

            #region put local directory on controller
            try
            {
                _controller.AuthenticationSystem.DemandGrant(ControllersNS.Grant.WriteFtp);
                status = "Acquired the WriteFTP grant.";
                Log(status);
            }
            catch (Exception e)
            {
                status = $"Could not acquire the WriteFTP grant for the current user: {e.Message}";
                Log(status);
                return false;
            }
            bool isPut = PutDirectoryOnController(_localAdditionalDirectory, _remoteAdditionalDirectory, out status);
            Log(status);

            if (!isPut)
            {
                return false;
            }
            #endregion

            //Complete method it not load to task
            if (!loadToTask)
            {
                status = "Uploaded the RAPID module.";
                Log(status);
                return true;
            }
                
            #region load module from directory
            using (ControllersNS.Mastership master = ControllersNS.Mastership.Request(_controller))
            {
                try
                {
                    _controller.AuthenticationSystem.DemandGrant(ControllersNS.Grant.LoadRapidProgram);
                    status = "Acquired the LoadRapidProgram grant.";
                    Log(status);
                }
                catch (Exception e)
                {
                    status = $"Could not acquire the LoadRapidProgram grant: {e.Message}.";
                    Log(status);
                    return false;
                }

                try
                {
                    foreach (string filePathRemote in remotefilePaths)
                    {
                        task.LoadModuleFromFile(filePathRemote, RapidDomainNS.RapidLoadMode.Replace);

                        status = "Loaded a module from the filesystem of the controller to the controller task.";
                        Log(status);
                    }
                }
                catch (Exception e)
                {
                    status = $"Could not load the module from the filesystem of the controller to the controller task: {e.Message}.";
                    Log(status);
                    return false;
                }
                finally
                {
                    master.Release();
                }
            }
            #endregion

            status = "Uploaded and loaded the RAPID module(s).";
            Log(status);

            return true;
        }

        /// <summary>
        /// Uploads a system module to the controller and loads it into the given task -- or, if
        /// <paramref name="taskName"/> is null or empty, into every available task -- the same
        /// way a regular module is loaded into a single task.
        /// </summary>
        /// <remarks>
        /// Previously, system modules were uploaded to HOME:/Robot Components/System Modules and
        /// registered in the controller's SYS configuration domain for automatic AllTask-shared
        /// loading. That required a warm restart on every upload and has proven unreliable in
        /// practice. This instead loads the module file directly into the target task(s) the same
        /// way <see cref="UploadModule"/> loads a regular module into one task -- no restart needed.
        /// <para>
        /// Uploading to every task (rather than a single one, like a regular module) used to be
        /// the only available behavior for a system module, unconditionally. It's now opt-in via
        /// <paramref name="taskName"/> being left null/empty -- the default is a single task, the
        /// one given, matching a regular module and requiring the caller to explicitly ask for
        /// every task instead (see the "Upload to all tasks" option on <see cref="Forms.PickTaskForm"/>,
        /// surfaced through <see cref="UploadHelperModules"/>'s systemModulesToAllTasks parameter).
        /// </para>
        /// <para>
        /// Because the module still carries the SYSMODULE attribute, PERS and CONST data declared
        /// before its first routine still resolve to a single instance shared across every task
        /// that loads it, regardless of this different loading mechanism. VAR data does not get
        /// this treatment: each task gets its own independent copy. Any VAR declared in that
        /// shared-data section is reported back via <paramref name="warnings"/>, since it looks
        /// shared (declared once, before any routine) but silently is not -- see
        /// <see cref="HelperMethods.FindNonSharedModuleData"/>.
        /// </para>
        /// A task whose <see cref="RapidDomainNS.TaskExecutionStatus"/> is
        /// <see cref="RapidDomainNS.TaskExecutionStatus.Running"/> is skipped rather than aborting
        /// the whole upload; skipped and failed tasks are both reported in <paramref name="status"/>.
        /// </remarks>
        /// <param name="module"> The module to upload. </param>
        /// <param name="status"> The status message. </param>
        /// <param name="warnings">
        /// Non-fatal warnings about data that was declared in the module's shared-data section
        /// with a keyword other than PERS or CONST, and will therefore not actually be shared
        /// between the tasks the module is loaded into. Empty if there are none.
        /// </param>
        /// <param name="taskName">
        /// The single task to load the module into. Null or empty loads it into every available
        /// task instead.
        /// </param>
        /// <returns>
        /// True if the module was loaded into at least one task, false on failure.
        /// </returns>
        public bool UploadSystemModule(List<string> module, out string status, out List<string> warnings, string taskName = null)
        {
            status = "Started the upload of a system RAPID module.";
            Log(status);
            warnings = new List<string>();

            #region checks
            if (_isEmpty == true)
            {
                status = "Could not upload the module: The controller is empty.";
                Log(status);
                return false;
            }

            if (module.Count < 2)
            {
                status = "Could not upload the module: No module defined.";
                Log(status);
                return false;
            }

            if (!module[0].StartsWith("MODULE "))
            {
                status = "Could not upload the module: The provided module is invalid. Provide a module that starts with MODULE.";
                Log(status);
                return false;
            }

            if (!module[module.Count - 1].Equals("ENDMODULE"))
            {
                status = "Could not upload the module: The provided module is invalid. Provide a module that ends with ENDMODULE.";
                Log(status);
                return false;
            }

            if (_tasks.Count == 0)
            {
                status = "Could not upload the module: No tasks found on the controller.";
                Log(status);
                return false;
            }

            RapidDomainNS.Task singleTargetTask = null;

            if (!string.IsNullOrEmpty(taskName))
            {
                if (TryPickTask(taskName, out singleTargetTask) == false)
                {
                    status = "Could not pick the task from the controller: The task name is invalid.";
                    Log(status);
                    return false;
                }
            }

            status = "Retreiving Module name from module content.";
            Log(status);
            string moduleName = module[0].Substring(7).Trim();
            moduleName = moduleName.Split(' ')[0];

            // Validate module name to prevent path traversal (OWASP A03, issue #36)
            if (!HelperMethods.IsValidRapidIdentifier(moduleName))
            {
                status = "Could not upload the module: The module name is not a valid RAPID identifier.";
                Log(status);
                return false;
            }

            moduleName += ".SYS";
            status = $"Module name retreived: {moduleName}";
            #endregion

            #region write temporary file to local directory
            try
            {
                if (!Directory.Exists(_localDirectory))
                {
                    Directory.CreateDirectory(_localDirectory);

                    status = $"Created the local temporary directory: {_localDirectory}";
                    Log(status);
                }
            }
            catch
            {
                status = $"Could not create the local temporary directory: {_localDirectory}";
                Log(status);
                return false;
            }

            //Delete all files in the local directory before writing new ones.
            foreach (string file in Directory.GetFiles(_localDirectory))
            {
                try
                {
                    File.Delete(file);
                }
                catch (Exception ex)
                {
                    status = $"Could not delete file {file} from the local directory: {ex.Message}";
                    Log(status);
                    return false;
                }
            }

            string filePathLocal = Path.Combine(_localDirectory, moduleName);

            if (!HelperMethods.IsPathWithinDirectory(_localDirectory, filePathLocal))
            {
                status = "Could not upload the module: The resolved file path escapes the target directory.";
                Log(status);
                return false;
            }

            try
            {
                using (StreamWriter writer = new StreamWriter(filePathLocal, false))
                {
                    for (int i = 0; i < module.Count; i++)
                    {
                        writer.WriteLine(module[i]);
                    }
                }

                status = "Wrote the module to the local temporary directory.";
                Log(status);
            }
            catch (Exception ex)
            {
                status = $"Could not write the module to the local temporary directory: {ex.Message}";
                Log(status);
                return false;
            }
            #endregion

            #region put local directory on controller
            try
            {
                _controller.AuthenticationSystem.DemandGrant(ControllersNS.Grant.WriteFtp);
                status = "Acquired the WriteFTP grant.";
                Log(status);
            }
            catch (Exception e)
            {
                status = $"Could not acquire the WriteFTP grant for the current user: {e.Message}";
                Log(status);
                return false;
            }
            bool isPut = PutDirectoryOnController(_localDirectory, _remoteDirectory, out status);
            Log(status);

            if (!isPut)
            {
                return false;
            }
            #endregion

            #region load module into the target task(s)
            List<RapidDomainNS.Task> targetTasks = singleTargetTask == null
                ? _tasks
                : new List<RapidDomainNS.Task> { singleTargetTask };

            List<string> loadedTasks = new List<string>();
            List<string> skippedTasks = new List<string>();
            List<string> failedTasks = new List<string>();

            using (ControllersNS.Mastership master = ControllersNS.Mastership.Request(_controller))
            {
                try
                {
                    _controller.AuthenticationSystem.DemandGrant(ControllersNS.Grant.LoadRapidProgram);
                    status = "Acquired the LoadRapidProgram grant.";
                    Log(status);
                }
                catch (Exception e)
                {
                    status = $"Could not acquire the LoadRapidProgram grant: {e.Message}.";
                    Log(status);
                    return false;
                }

                string filePathRemote = Path.Combine(_remoteDirectory, moduleName);

                if (!HelperMethods.IsPathWithinDirectory(_remoteDirectory, filePathRemote))
                {
                    status = "Could not upload the module: The resolved remote file path escapes the target directory.";
                    Log(status);
                    return false;
                }

                try
                {
                    foreach (RapidDomainNS.Task task in targetTasks)
                    {
                        if (task.ExecutionStatus == RapidDomainNS.TaskExecutionStatus.Running)
                        {
                            skippedTasks.Add(task.Name);
                            continue;
                        }

                        try
                        {
                            task.LoadModuleFromFile(filePathRemote, RapidDomainNS.RapidLoadMode.Replace);
                            loadedTasks.Add(task.Name);
                        }
                        catch (Exception e)
                        {
                            failedTasks.Add($"{task.Name} ({e.Message})");
                        }
                    }
                }
                finally
                {
                    master.Release();
                }
            }
            #endregion

            if (loadedTasks.Count == 0)
            {
                status = "Could not load the system module into any task.";
                if (skippedTasks.Count > 0) { status += $" Skipped (running): {string.Join(", ", skippedTasks)}."; }
                if (failedTasks.Count > 0) { status += $" Failed: {string.Join(", ", failedTasks)}."; }
                Log(status);
                return false;
            }

            status = $"Uploaded the system module and loaded it into task(s) {string.Join(", ", loadedTasks)}.";
            if (skippedTasks.Count > 0) { status += $" Skipped (running): {string.Join(", ", skippedTasks)}."; }
            if (failedTasks.Count > 0) { status += $" Failed: {string.Join(", ", failedTasks)}."; }

            #region sweep the shared-data section for data that will not actually be shared
            List<string> nonSharedData = HelperMethods.FindNonSharedModuleData(module);

            if (nonSharedData.Count > 0)
            {
                string warning = $"Module {moduleName} declares data with a VAR keyword before its first routine: " +
                    $"{string.Join("; ", nonSharedData)}. Only PERS and CONST data declared there is shared between " +
                    "tasks; this VAR data will get an independent copy per task.";
                warnings.Add(warning);
                status += $" WARNING: {warning}";
                Log(warning);
            }
            #endregion

            Log(status);

            return true;
        }

        /// <summary>
        /// Removes all the files from the local folder with temporary files. 
        /// </summary>
        /// <returns> True on success, false on failure. </returns>
        public bool ClearLocalTemporaryDirectory()
        {
            try
            {
                if (Directory.Exists(_localDirectory))
                {
                    DirectoryInfo directory = new DirectoryInfo(_localDirectory);
                    FileInfo[] files = directory.GetFiles();

                    for (int i = 0; i < files.Length; i++)
                    {
                        files[i].Delete();
                    }
                }

                if (Directory.Exists(_localAdditionalDirectory))
                {
                    DirectoryInfo directory = new DirectoryInfo(_localAdditionalDirectory);
                    FileInfo[] files = directory.GetFiles();

                    for (int i = 0; i < files.Length; i++)
                    {
                        files[i].Delete();
                    }
                }

                Log("Cleared the local directory with temporary files.");

                return true;
            }
            catch (Exception e)
            {
                Log($"Failed to clear the local directory with temporary files: {e.Message}");

                return false;
            }
        }

        /// <summary>
        /// Sets the Programing pointer at specific routine in specified task. 
        /// </summary>
        /// <param name="task"> The name of the task, </param>
        /// <param name="routine"> The name of the routine. </param>
        /// <returns> 
        /// True on success, false on failure. 
        /// </returns>
        private bool SetProgramPointer(string task, string routine)
        {
            //TODO: Therefore it is a private. 

            return false;
        }

        /// <summary>
        /// Resets all the program pointers to the main routine. 
        /// </summary>
        /// <param name="status"> The status message, </param>
        /// <returns> 
        /// True on success, false on failure. 
        /// </returns>
        public bool ResetProgramPointers(out string status)
        {
            bool succeeded = false;
            status = "";

            if (_isEmpty == true)
            {
                status = "Failed to reset the program pointers. The controller is empty.";
                Log(status);
                return succeeded;
            }

            using (ControllersNS.Mastership master = ControllersNS.Mastership.Request(_controller))
            {
                if (_controller.OperatingMode == ControllersNS.ControllerOperatingMode.Auto)
                {
                    try
                    {
                        _controller.AuthenticationSystem.DemandGrant(ControllersNS.Grant.ExecuteRapid);
                    }
                    catch (Exception e)
                    {
                        status = $"Could not acquire the ExecuteRapid grant: {e.Message}";
                        Log(status);
                        return false;
                    }

                    try
                    {
                        RapidDomainNS.Task[] tasks = _controller.Rapid.GetTasks();

                        for (int i = 0; i < tasks.Length; i++)
                        {
                            tasks[i].ResetProgramPointer();
                        }

                        status = "Reset of the program pointers succeeded.";
                        Log(status);

                        succeeded = true;

                    }
                    catch (Exception e)
                    {
                        status = $"Could not reset the program pointers: {e.Message}";
                        Log(status);

                        succeeded = false;
                    }
                    finally
                    {
                        master.Release();
                    }
                }
            }

            return succeeded;
        }

        /// <summary>
        /// Resets the program pointer of a given task. 
        /// </summary>
        /// <param name="taskName"> The task name. </param>
        /// <param name="status">The status message. </param>
        /// <returns> 
        /// True on success, false on failure. 
        /// </returns>
        public bool ResetProgramPointer(string taskName, out string status)
        {
            bool succeeded = false;
            status = "";

            if (_isEmpty == true)
            {
                status = "Could not reset the program pointer: The controller is empty.";
                Log(status);
                return succeeded;
            }

            using (ControllersNS.Mastership master = ControllersNS.Mastership.Request(_controller))
            {
                if (_controller.OperatingMode == ControllersNS.ControllerOperatingMode.Auto)
                {
                    try
                    {
                        _controller.AuthenticationSystem.DemandGrant(ControllersNS.Grant.ExecuteRapid);
                    }
                    catch (Exception e)
                    {
                        status = $"Could not acquire the ExecuteRapid grant: {e.Message}";
                        Log(status);
                        return false;
                    }

                    try
                    {
                        RapidDomainNS.Task task = _controller.Rapid.GetTask(taskName);
                        task.ResetProgramPointer();

                        status = "Reset of the program pointer succeeded.";
                        Log(status);

                        succeeded = true;

                    }
                    catch (Exception e)
                    {
                        status = $"Could not reset the program pointer: {e.Message}";
                        Log(status);

                        succeeded = false;
                    }
                    finally
                    {
                        master.Release();
                    }
                }

            }

            return succeeded;
        }

        /// <summary>
        /// Makes a call to run the program. 
        /// </summary>
        /// <param name="status"> The status message. </param>
        /// <returns> 
        /// True on success, false on failure. 
        /// </returns>
        public bool RunProgram(out string status)
        {
            if (_isEmpty == true)
            {
                status = "Could not start the program: The controller is empty.";
                Log(status);
                return false;
            }

            if (_controller.OperatingMode != ControllersNS.ControllerOperatingMode.Auto)
            {
                status = "Could not start the program: The controller is not set in automatic mode.";
                Log(status);
                return false;
            }

            else if (_controller.State != ControllersNS.ControllerState.MotorsOn)
            {
                status = "Could not start the program: The motors are not on.";
                Log(status);
                return false;
            }

            else
            {
                using (ControllersNS.Mastership master = ControllersNS.Mastership.Request(_controller))
                {
                    try
                    {
                        _controller.Rapid.Start(RapidDomainNS.RegainMode.Continue, RapidDomainNS.ExecutionMode.Continuous, RapidDomainNS.ExecutionCycle.Once, RapidDomainNS.StartCheck.CallChain);
                    }
                    finally
                    {
                        master.Release();
                    }
                }

                status = "Program started.";
                Log(status);

                return true;
            }
        }

        /// <summary>
        /// Makes a call to stop the program. 
        /// </summary>
        /// <param name="status"> The status message. </param>
        /// <returns> 
        /// True on success, false on failure.
        /// </returns>
        public bool StopProgram(out string status)
        {
            if (_isEmpty == true)
            {
                status = "Could not stop the program: The controller is empty.";
                Log(status);
                return false;
            }

            if (_controller.OperatingMode != ControllersNS.ControllerOperatingMode.Auto)
            {
                status = "Could not stop the program: The controller is not set in automatic mode.";
                Log(status);
                return false;
            }
            else
            {
                using (ControllersNS.Mastership master = ControllersNS.Mastership.Request(_controller))
                {
                    try
                    {
                        _controller.Rapid.Stop(RapidDomainNS.StopMode.Instruction);
                    }
                    finally
                    {
                        master.Release();
                    }
                }

                status = "Program stopped.";
                Log(status);
                return true;
            }
        }

        /// <summary>
        /// Returns the value from the configuration database for a given path. 
        /// </summary>
        /// <param name="domain"> The domain name. </param>
        /// <param name="type"> The type name. </param>
        /// <param name="instance"> The instance name. </param>
        /// <param name="attribute">TThe attribute name. </param>
        /// <returns> 
        /// A value from the configuration database. 
        /// </returns>
        public string ReadConfigurationDomain(string domain, string type, string instance, string attribute)
        {
            if (_isEmpty == true)
            {
                return "";
            }

            return _controller.Configuration.Read(domain, type, instance, attribute);
        }

        /// <summary>
        /// Returns the rapid value of a specified path.
        /// </summary>
        /// <param name="task"> The task name. </param>
        /// <param name="module"> The module name. </param>
        /// <param name="variable"> The variable name. </param>
        /// <returns> 
        /// The rapid value as a RAPID data string. 
        /// </returns>
        public string ReadRapidDomain(string task, string module, string variable)
        {
            if (_isEmpty == true)
            {
                return "";
            }

            return _controller.Rapid.GetRapidData(task, module, variable).StringValue;
        }
        #endregion

        #region file transfer
        /// <summary>
        /// Puts a local directory on the file system of the controller (relative to its HOME directory),
        /// overwriting existing files.
        /// </summary>
        /// <remarks>
        /// For a virtual controller on this PC, the ABB PC SDK does not transfer the files but writes them
        /// into the controller's HOME folder itself (RobFileTransferLocalVC). Under .NET Framework 4.8
        /// (Rhino 7) that fails inside the SDK with "Illegal characters in path" and nothing is written;
        /// .NET 8 and later (Rhino 8 and 9) do not run that path check. In that case the files are copied
        /// into the HOME folder directly, which is a local folder for such a controller
        /// (FileSystem.RemoteDirectory). Real controllers use the network transfer.
        /// </remarks>
        /// <param name="localDirectory"> The local directory to put on the controller. </param>
        /// <param name="remoteDirectory"> The target directory, relative to the controller's HOME directory. </param>
        /// <param name="status"> The status message. </param>
        /// <returns> True on success, false otherwise. </returns>
        private bool PutDirectoryOnController(string localDirectory, string remoteDirectory, out string status)
        {
            try
            {
                _controller.FileSystem.PutDirectory(localDirectory, remoteDirectory, true);
                status = "Put the local temporary directory to the filesystem of the controller.";
                return true;
            }
            catch (Exception e) when (_controller.IsVirtual && ContainsArgumentException(e) && TryGetLocalHomeDirectory(out string home))
            {
                try
                {
                    string target = Path.GetFullPath(Path.Combine(home, remoteDirectory));

                    if (!HelperMethods.IsPathWithinDirectory(home, target))
                    {
                        status = "Could not put the local temporary directory to the filesystem of the controller: The resolved path escapes the HOME directory of the controller.";
                        return false;
                    }

                    CopyDirectory(localDirectory, target);
                    status = "Put the local temporary directory to the filesystem of the virtual controller (copied into its HOME folder directly).";
                    return true;
                }
                catch (Exception copyException)
                {
                    status = $"Could not put the local temporary directory to the filesystem of the controller: {InnermostMessage(e)} Copying it into the HOME folder of the virtual controller failed too: {copyException.Message}";
                    return false;
                }
            }
            catch (Exception e)
            {
                status = $"Could not put the local temporary directory to the filesystem of the controller: {InnermostMessage(e)}";
                return false;
            }
        }

        /// <summary>
        /// Gets the HOME directory of a virtual controller running on this PC as a local folder.
        /// </summary>
        /// <param name="home"> The full local path of the HOME directory. </param>
        /// <returns> True if the HOME directory is a local folder that exists, false otherwise. </returns>
        private bool TryGetLocalHomeDirectory(out string home)
        {
            home = null;

            try
            {
                string remote = _controller.FileSystem.RemoteDirectory;

                if (string.IsNullOrEmpty(remote) || !Path.IsPathRooted(remote))
                {
                    return false;
                }

                home = Path.GetFullPath(remote);
                return Directory.Exists(home);
            }
            catch
            {
                home = null;
                return false;
            }
        }

        /// <summary>
        /// Copies a directory with its files and subdirectories, overwriting existing files.
        /// </summary>
        /// <param name="source"> The source directory. </param>
        /// <param name="target"> The target directory. </param>
        private static void CopyDirectory(string source, string target)
        {
            Directory.CreateDirectory(target);

            foreach (string file in Directory.GetFiles(source))
            {
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
            }

            foreach (string directory in Directory.GetDirectories(source))
            {
                CopyDirectory(directory, Path.Combine(target, Path.GetFileName(directory)));
            }
        }

        /// <summary>
        /// Returns true if the exception or one of its inner exceptions is an ArgumentException.
        /// </summary>
        /// <param name="e"> The exception. </param>
        /// <returns> True if an ArgumentException is in the chain, false otherwise. </returns>
        private static bool ContainsArgumentException(Exception e)
        {
            for (Exception ex = e; ex != null; ex = ex.InnerException)
            {
                if (ex is ArgumentException)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Returns the message of the innermost exception. The PC SDK wraps the actual reason in
        /// exceptions without a meaningful message.
        /// </summary>
        /// <param name="e"> The exception. </param>
        /// <returns> The innermost message. </returns>
        private static string InnermostMessage(Exception e)
        {
            Exception ex = e;

            while (ex.InnerException != null)
            {
                ex = ex.InnerException;
            }

            return ex.Message;
        }
        #endregion

        #region static properties
        /// <summary>
        /// Gets the controllers found in the network. 
        /// </summary>
        /// <remarks> 
        /// Call the static method GetControllers first to scan the network. 
        /// Call Initialize before using one of the controllers. 
        /// </remarks>
        public static List<Controller> Controllers
        {
            get { return _controllers; }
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
                if (_controller == null) return false;
                return true;
            }
        }

        /// <summary>
        /// Gets the controller instance. 
        /// </summary>
        public ControllersNS.Controller ControllerABB
        {
            get { return _controller; }
        }

        /// <summary>
        /// Gets the list with controller tasks. 
        /// </summary>
        public List<RapidDomainNS.Task> TasksABB
        {
            get { return _tasks; }
        }

        /// <summary>
        /// Gets the task names. 
        /// </summary>
        public List<string> TaskNames
        {
            get { return _tasks.ConvertAll(item => item.Name); }
        }

        /// <summary>
        /// Gets the name of the controller. 
        /// </summary>
        public string Name
        {
            get { return _controller.Name; }
        }

        /// <summary>
        /// Gets the set username. 
        /// </summary>
        public string UserName
        {
            get { return _userInfo.Name; }
        }

        /// <summary>
        /// Gets the logger. 
        /// </summary>
        public List<string> Logger
        {
            get { return _logger; }
        }

        /// <summary>
        /// Gets a value indicating whether or not the controller instance is empty.
        /// </summary>
        /// <remarks>
        /// If empty, there is no ABB controller instance defined inside this instance.
        /// </remarks>
        public bool IsEmpty
        {
            get { return _isEmpty; }
        }

        /// <summary>
        /// Gets a value indicating whether or not the controller instance is initialized.
        /// </summary>
        public bool IsInitialized
        {
            get { return _isInitialized; }
        }

        /// <summary>
        /// Gets the analog inputs. 
        /// </summary>
        public List<Signal> AnalogInputs
        {
            get { return _analogInputs; }
        }

        /// <summary>
        /// Gets the analog outputs. 
        /// </summary>
        public List<Signal> AnalogOutputs
        {
            get { return _analogOutputs; }
        }

        /// <summary>
        /// Gets the digital inputs. 
        /// </summary>
        public List<Signal> DigitalInputs
        {
            get { return _digitalInputs; }
        }

        /// <summary>
        /// Gets the analog outputs. 
        /// </summary>
        public List<Signal> DigitalOutputs
        {
            get { return _digitalOutputs; }
        }

        /// <summary>
        /// Gets the group inputs. 
        /// </summary>
        public List<Signal> GroupInputs
        {
            get { return _groupInputs; }
        }

        /// <summary>
        /// Gets the group outputs. 
        /// </summary>
        public List<Signal> GroupOutputs
        {
            get { return _groupOutputs; }
        }
        #endregion

        #region events
        private bool SubscribeToEvents()
        {
            if (_isEmpty == true)
            {
                Log("Could not subscribe the events. The controller is empty.");
                return false;
            }

            try
            {
                _controller.EventLog.MessageWritten += OnMessageWrittenEvent;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private bool UnSubscribeEvents()
        {
            if (_isEmpty == true)
            {
                Log("Could not unsubscribe any events. The controller is empty.");
                return false;
            }

            try
            {
                _controller.EventLog.MessageWritten -= OnMessageWrittenEvent;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private void OnMessageWrittenEvent(object sender, ControllersNS.EventLogDomain.MessageWrittenEventArgs e)
        {
            Log(e.Message.Body);
        }
        #endregion
    }
}