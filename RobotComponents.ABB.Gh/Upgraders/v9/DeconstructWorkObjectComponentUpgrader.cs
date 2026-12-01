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
// Grasshopper Libs
using Grasshopper.Kernel;
// RobotComponents
using RobotComponents.ABB.Gh.Components.Deconstruct.Definitions;
using RobotComponents.ABB.Gh.Utils;

namespace RobotComponents.ABB.Gh.Upgraders
{
    /// <summary>
    /// Upgrades DeconstructWorkObjectComponent_OBSOLETE (guid 1E29AF75-A85C-465C-AA44-561570CCD0AE)
    /// instances to the live DeconstructWorkObjectComponent (guid b7b15daa-586a-4ee8-a7c8-3157dfe0a6ac).
    /// (Until v10 this targeted fe769cd8-5378-410c-b8ba-f20a45a5d82b, now DeconstructWorkObjectComponent_OBSOLETE2;
    /// it now upgrades straight to the current component in one step.)
    /// </summary>
    /// <remarks>
    /// Reference list — old -&gt; new parameter mapping (a User Frame output was inserted at index 1,
    /// Plane was renamed Object Frame):
    ///   Inputs:
    ///     0  Work Object    (Param_WorkObject, item)   -&gt; 0  Work Object    (unchanged)
    ///   Outputs:
    ///     0  Name           (text)                     -&gt; 0  Name           (unchanged)
    ///     -                                            -&gt; 1  User Frame     (plane, new)
    ///     1  Plane     (WP) (plane)                    -&gt; 2  Object Frame (OF) (now in world coordinates: object frame
    ///                                                        transformed by the user frame; identical for a world XY user frame)
    ///     2  External Axis  (Param_ExternalAxis)       -&gt; 3  External Axis  (unchanged)
    /// </remarks>
    public class DeconstructWorkObjectComponentUpgrader : IGH_UpgradeObject
    {
        /// <inheritdoc/>
        public DateTime Version => new DateTime(2026, 11, 28);

        /// <inheritdoc/>
        public Guid UpgradeFrom => new Guid("1E29AF75-A85C-465C-AA44-561570CCD0AE");

        /// <inheritdoc/>
        public Guid UpgradeTo => new Guid("b7b15daa-586a-4ee8-a7c8-3157dfe0a6ac");

        /// <inheritdoc/>
        public IGH_DocumentObject Upgrade(IGH_DocumentObject target, GH_Document document)
        {
            if (!(target is IGH_Component oldComponent)) { return null; }

            DeconstructWorkObjectComponent newComponent = new DeconstructWorkObjectComponent();

            UpgradeHelpers.MigrateInputByIndex(oldComponent, 0, newComponent, 0);

            UpgradeHelpers.MigrateOutputByIndex(oldComponent, 0, newComponent, 0);
            UpgradeHelpers.MigrateOutputByIndex(oldComponent, 1, newComponent, 2);
            UpgradeHelpers.MigrateOutputByIndex(oldComponent, 2, newComponent, 3);

            if (!GH_UpgradeUtil.SwapComponents(oldComponent, newComponent, false)) { return null; }
            UpgradeHelpers.MigrateGroupMembership(oldComponent, newComponent, document);
            HelperMethods.ApplyFullNamesPreference(newComponent);
            return newComponent;
        }
    }
}
