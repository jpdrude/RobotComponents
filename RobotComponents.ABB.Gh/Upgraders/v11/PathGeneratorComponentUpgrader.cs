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
// Grasshopper Libs
using GH_IO.Serialization;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Parameters;
using Grasshopper.Kernel.Types;
// RobotComponents
using RobotComponents.ABB.Gh.Components.Simulation;
using RobotComponents.ABB.Gh.Utils;

namespace RobotComponents.ABB.Gh.Upgraders
{
    /// <summary>
    /// Upgrades PathGeneratorComponent_OBSOLETE5 instances (guid AD47879C-5127-47DE-966D-D8AEBFB7DC61:
    /// the Path Generator of upstream Robot Components 4.2.0, which this fork loads into a hidden frozen
    /// copy) to the live PathGeneratorComponent (guid 8EFB8932-41EB-48EF-8B09-798843A8610C).
    /// </summary>
    /// <remarks>
    /// Reference list — old -&gt; new parameter mapping (identical shape, no type changes):
    ///   Inputs:
    ///     0  Robot            (Param_Robot, item)   -&gt; 0  Robot            (unchanged)
    ///     1  Actions          (Param_Action, list)  -&gt; 1  Actions          (unchanged)
    ///     2  Interpolations   (integer, item)       -&gt; 2  Interpolations   (unchanged)
    ///     3  Animation Slider (number, item)        -&gt; 3  Animation Slider (unchanged)
    ///     4  Update           (boolean, item)       -&gt; 4  Update           (unchanged)
    ///   Outputs (optional, switched on from the right-click menu, so matched by Name; the index of
    ///   each depends on which others are shown, in this fixed order):
    ///     Path (always shown), Movement, Movements, Robot End Plane, Robot End Planes,
    ///     Robot Joint Position, Robot Joint Positions, Configuration Data, Configuration Datas,
    ///     External Axis Planes, External Joint Position, External Joint Positions, Time,
    ///     Error Messages, Posed Meshes -&gt; the same outputs on the new instance.
    /// Values typed into the unwired Interpolations, Animation Slider and Update inputs (persistent
    /// data), the Preview Path / Preview Posed Meshes settings and each output's preview on/off state
    /// are carried over.
    /// </remarks>
    public class PathGeneratorComponentUpgrader : IGH_UpgradeObject
    {
        /// <inheritdoc/>
        public DateTime Version => new DateTime(2026, 12, 3);

        /// <inheritdoc/>
        public Guid UpgradeFrom => new Guid("AD47879C-5127-47DE-966D-D8AEBFB7DC61");

        /// <inheritdoc/>
        public Guid UpgradeTo => new Guid("8EFB8932-41EB-48EF-8B09-798843A8610C");

        /// <inheritdoc/>
        public IGH_DocumentObject Upgrade(IGH_DocumentObject target, GH_Document document)
        {
            if (!(target is IGH_Component oldComponent)) { return null; }

            // The preview settings are only stored in the old instance's own fields: read them back
            // from what it would write to a file (same keys in upstream 4.2.0 and in this fork).
            GH_LooseChunk state = new GH_LooseChunk("PathGeneratorUpgrade");
            oldComponent.Write(state);
            bool previewPath = state.ItemExists("Preview Path") ? state.GetBoolean("Preview Path") : true;
            bool previewMesh = state.ItemExists("Preview Posed Meshes") ? state.GetBoolean("Preview Posed Meshes") : true;

            List<string> outputNames = oldComponent.Params.Output.Select(p => p.Name).ToList();

            PathGeneratorComponent newComponent = new PathGeneratorComponent();
            newComponent.ConfigureForUpgrade(outputNames, previewPath, previewMesh);

            for (int i = 0; i < 5; i++)
            {
                UpgradeHelpers.MigrateInputByIndex(oldComponent, i, newComponent, i);
            }

            CopyPersistentData<Param_Integer, GH_Integer>(oldComponent, newComponent, 2);
            CopyPersistentData<Param_Number, GH_Number>(oldComponent, newComponent, 3);
            CopyPersistentData<Param_Boolean, GH_Boolean>(oldComponent, newComponent, 4);

            foreach (string name in outputNames)
            {
                UpgradeHelpers.MigrateOutputByName(oldComponent, name, newComponent, name);

                IGH_Param oldParam = oldComponent.Params.Output.FirstOrDefault(p => p.Name == name);
                IGH_Param newParam = newComponent.Params.Output.FirstOrDefault(p => p.Name == name);
                if (oldParam is IGH_PreviewObject oldPreview && newParam is IGH_PreviewObject newPreview)
                {
                    newPreview.Hidden = oldPreview.Hidden;
                }
            }

            if (!GH_UpgradeUtil.SwapComponents(oldComponent, newComponent, false)) { return null; }
            UpgradeHelpers.MigrateGroupMembership(oldComponent, newComponent, document);
            HelperMethods.ApplyFullNamesPreference(newComponent);
            return newComponent;
        }

        private static void CopyPersistentData<TParam, TGoo>(IGH_Component oldComponent, IGH_Component newComponent, int index)
            where TParam : GH_PersistentParam<TGoo>
            where TGoo : class, IGH_Goo
        {
            if (index >= oldComponent.Params.Input.Count || index >= newComponent.Params.Input.Count) { return; }

            if (oldComponent.Params.Input[index] is TParam oldParam && newComponent.Params.Input[index] is TParam newParam)
            {
                newParam.PersistentData.Clear();
                newParam.PersistentData.AppendRange(oldParam.PersistentData.AllData(true).Cast<TGoo>());
            }
        }
    }
}
