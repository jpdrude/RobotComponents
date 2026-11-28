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
    /// Upgrades WorkObjectComponent_OBSOLETE2 (guid 79EC45E0-CA61-4658-9DDD-FA8A38290794)
    /// instances to the live WorkObjectComponent (guid fd61d25d-92ef-41e4-a036-a3c3cb685d04).
    /// </summary>
    /// <remarks>
    /// Reference list — old -&gt; new parameter mapping (a User Frame input was inserted at index 2):
    ///   Inputs:
    ///     0  Name           (text, item)               -&gt; 0  Name           (unchanged)
    ///     1  Plane          (plane, item)              -&gt; 1  Plane          (unchanged)
    ///     -                                            -&gt; 2  User Frame     (plane, item, new, default world XY)
    ///     2  External Axis  (Param_ExternalAxis, item) -&gt; 3  External Axis  (unchanged)
    ///   Outputs:
    ///     0  Work Object (Param_WorkObject) -&gt; 0  Work Object
    /// Values typed into an unwired Name or Plane input (persistent data) are carried over. The new
    /// User Frame defaults to world XY, so the upgraded component writes the same wobjdata as before.
    /// </remarks>
    public class WorkObjectComponentUpgrader : IGH_UpgradeObject
    {
        /// <inheritdoc/>
        public DateTime Version => new DateTime(2026, 11, 28);

        /// <inheritdoc/>
        public Guid UpgradeFrom => new Guid("79EC45E0-CA61-4658-9DDD-FA8A38290794");

        /// <inheritdoc/>
        public Guid UpgradeTo => new Guid("fd61d25d-92ef-41e4-a036-a3c3cb685d04");

        /// <inheritdoc/>
        public IGH_DocumentObject Upgrade(IGH_DocumentObject target, GH_Document document)
        {
            if (!(target is IGH_Component oldComponent)) { return null; }

            WorkObjectComponent newComponent = new WorkObjectComponent();

            UpgradeHelpers.MigrateInputByIndex(oldComponent, 0, newComponent, 0);
            UpgradeHelpers.MigrateInputByIndex(oldComponent, 1, newComponent, 1);
            UpgradeHelpers.MigrateInputByIndex(oldComponent, 2, newComponent, 3);

            if (oldComponent.Params.Input[0] is Param_String oldName && newComponent.Params.Input[0] is Param_String newName)
            {
                newName.PersistentData.Clear();
                newName.PersistentData.AppendRange(oldName.PersistentData.AllData(true).Cast<GH_String>());
            }

            if (oldComponent.Params.Input[1] is Param_Plane oldPlane && newComponent.Params.Input[1] is Param_Plane newPlane)
            {
                newPlane.PersistentData.Clear();
                newPlane.PersistentData.AppendRange(oldPlane.PersistentData.AllData(true).Cast<GH_Plane>());
            }

            UpgradeHelpers.MigrateOutputByIndex(oldComponent, 0, newComponent, 0);

            if (!GH_UpgradeUtil.SwapComponents(oldComponent, newComponent, false)) { return null; }
            UpgradeHelpers.MigrateGroupMembership(oldComponent, newComponent, document);
            HelperMethods.ApplyFullNamesPreference(newComponent);
            return newComponent;
        }
    }
}
