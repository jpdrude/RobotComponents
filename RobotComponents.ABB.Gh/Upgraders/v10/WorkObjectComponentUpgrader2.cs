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
using System.Linq;
// Grasshopper Libs
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Types;
// RobotComponents
using RobotComponents.ABB.Gh.Components.Definitions;
using RobotComponents.ABB.Gh.Utils;

namespace RobotComponents.ABB.Gh.Upgraders
{
    /// <summary>
    /// Upgrades WorkObjectComponent_OBSOLETE3 (guid fd61d25d-92ef-41e4-a036-a3c3cb685d04, the v1.6.0 component)
    /// instances to the live WorkObjectComponent (guid 6d3b8894-fbf9-4953-95db-710c4842b0f2).
    /// </summary>
    /// <remarks>
    /// Reference list — old -&gt; new parameter mapping (User Frame moved before the object frame,
    /// Plane renamed Object Frame; no type changes):
    ///   Inputs:
    ///     0  Name           (text, item)               -&gt; 0  Name              (unchanged)
    ///     1  Plane     (WP) (plane, item)              -&gt; 2  Object Frame (OF) (same type)
    ///     2  User Frame (UF) (plane, item)             -&gt; 1  User Frame   (UF) (same type)
    ///     3  External Axis  (Param_ExternalAxis, item) -&gt; 3  External Axis     (unchanged)
    ///   Outputs:
    ///     0  Work Object (Param_WorkObject) -&gt; 0  Work Object
    /// Values typed into an unwired Name, Plane or User Frame input (persistent data) are carried over.
    /// </remarks>
    public class WorkObjectComponentUpgrader2 : IGH_UpgradeObject
    {
        /// <inheritdoc/>
        public DateTime Version => new DateTime(2026, 12, 1);

        /// <inheritdoc/>
        public Guid UpgradeFrom => new Guid("fd61d25d-92ef-41e4-a036-a3c3cb685d04");

        /// <inheritdoc/>
        public Guid UpgradeTo => new Guid("6d3b8894-fbf9-4953-95db-710c4842b0f2");

        /// <inheritdoc/>
        public IGH_DocumentObject Upgrade(IGH_DocumentObject target, GH_Document document)
        {
            if (!(target is IGH_Component oldComponent)) { return null; }

            WorkObjectComponent newComponent = new WorkObjectComponent();

            UpgradeHelpers.MigrateInputByIndex(oldComponent, 0, newComponent, 0);
            UpgradeHelpers.MigrateInputByIndex(oldComponent, 1, newComponent, 2);
            UpgradeHelpers.MigrateInputByIndex(oldComponent, 2, newComponent, 1);
            UpgradeHelpers.MigrateInputByIndex(oldComponent, 3, newComponent, 3);

            if (oldComponent.Params.Input[0] is Param_String oldName && newComponent.Params.Input[0] is Param_String newName)
            {
                newName.PersistentData.Clear();
                newName.PersistentData.AppendRange(oldName.PersistentData.AllData(true).Cast<GH_String>());
            }

            CopyPersistentPlane(oldComponent, 1, newComponent, 2);
            CopyPersistentPlane(oldComponent, 2, newComponent, 1);

            UpgradeHelpers.MigrateOutputByIndex(oldComponent, 0, newComponent, 0);

            if (!GH_UpgradeUtil.SwapComponents(oldComponent, newComponent, false)) { return null; }
            UpgradeHelpers.MigrateGroupMembership(oldComponent, newComponent, document);
            HelperMethods.ApplyFullNamesPreference(newComponent);
            return newComponent;
        }

        private static void CopyPersistentPlane(IGH_Component oldComponent, int oldIndex, IGH_Component newComponent, int newIndex)
        {
            if (oldComponent.Params.Input[oldIndex] is Param_Plane oldParam && newComponent.Params.Input[newIndex] is Param_Plane newParam)
            {
                newParam.PersistentData.Clear();
                newParam.PersistentData.AppendRange(oldParam.PersistentData.AllData(true).Cast<GH_Plane>());
            }
        }
    }
}
