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
using System;
// Grasshopper Libs
using Grasshopper.Kernel;
// Rhino Libs
using Rhino.Geometry;
// RobotComponents Libs
using RobotComponents.ABB.Definitions;
using RobotComponents.ABB.Gh.Parameters.Definitions;
using RobotComponents.ABB.Gh.Components;

namespace RobotComponents.ABB.Gh.Obsolete
{
    /// <summary>
    /// RobotComponents Deconstruct Work Object component. OBSOLETE: frozen snapshot of the v1.6.0
    /// component (outputs Name, Plane, User Frame, External Axis) before the outputs were reordered
    /// and renamed to Name, User Frame, Object Frame, External Axis (v10). Kept so that existing
    /// files load and behave exactly as before.
    /// </summary>
    [Obsolete("This component is OBSOLETE and will be removed in the future. Use Deconstruct Work Object instead.", false)]
    public class DeconstructWorkObjectComponent_OBSOLETE2 : GH_RobotComponent
    {
        /// <summary>
        /// Initializes a new instance of the DeconstructWorkObject class.
        /// </summary>
        public DeconstructWorkObjectComponent_OBSOLETE2() : base("Deconstruct Work Object", "DeConWobj", "Deconstruct",
              "Deconstructs a Work Object into its parameters.")
        {
        }

        /// <summary>
        /// Registers all the input parameters for this component.
        /// </summary>
        protected override void RegisterInputParams(GH_InputParamManager pManager)
        {
            pManager.AddParameter(new Param_WorkObject(), "Work Object", "WO", "Work Object as Work Object", GH_ParamAccess.item);
        }

        /// <summary>
        /// Registers all the output parameters for this component.
        /// </summary>
        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.Register_StringParam("Name", "N", "Name as string");
            pManager.Register_PlaneParam("Plane", "WP", "Plane of the Work Object (object frame) in world coordinates as a Plane");
            pManager.Register_PlaneParam("User Frame", "UF", "User Frame of the Work Object in world coordinates as a Plane");
            pManager.RegisterParam(new Param_ExternalAxis(), "External Axis", "EA", "External Axis as External Axis");
        }

        /// <summary>
        /// This is the method that actually does the work.
        /// </summary>
        /// <param name="DA">The DA object is used to retrieve from inputs and store in outputs.</param>
        protected override void SolveInstance(IGH_DataAccess DA)
        {
            // Input variables
            WorkObject workObject = null;

            // Catch the input data
            if (!DA.GetData(0, ref workObject)) { return; }

            if (workObject != null)
            {
                // Check if the object is valid
                if (!workObject.IsValid)
                {
                    AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "The Work Object is invalid");
                }

                // Output
                // The object frame is stored relative to the user frame: express it in world coordinates,
                // i.e. the plane that goes into the Plane input of the Work Object component.
                Plane plane = new Plane(workObject.ObjectFrame);
                plane.Transform(Transform.PlaneToPlane(Plane.WorldXY, workObject.UserFrame));

                // Output
                DA.SetData(0, workObject.Name);
                DA.SetData(1, plane);
                DA.SetData(2, workObject.UserFrame);
                DA.SetData(3, workObject.ExternalAxis);
            }
        }

        #region properties
        /// <summary>
        /// Override the component exposure (makes the tab subcategory).
        /// Can be set to hidden, primary, secondary, tertiary, quarternary, quinary, senary, septenary, dropdown and obscure
        /// </summary>
        public override GH_Exposure Exposure
        {
            get { return GH_Exposure.hidden; }
        }

        /// <summary>
        /// Gets whether this object is obsolete.
        /// </summary>
        public override bool Obsolete
        {
            get { return true; }
        }

        /// <summary>
        /// Provides an Icon for the component
        /// </summary>
        protected override System.Drawing.Bitmap Icon
        {
            get { return Properties.Resources.DeconstructWorkObject_Icon; }
        }

        /// <summary>
        /// Gets the unique ID for this component. Do not change this ID after release.
        /// </summary>
        public override Guid ComponentGuid
        {
            get { return new Guid("fe769cd8-5378-410c-b8ba-f20a45a5d82b"); }
        }
        #endregion
    }
}