// SPDX-License-Identifier: GPL-3.0-or-later
// This file is part of Robot Components
// Project: https://github.com/RobotComponents/RobotComponents
//
// Copyright (c) 2022-2023 Arjen Deetman
// Copyright (c) 2026 EDEK Uni Kassel
//
// Authors:
//   - Arjen Deetman (2022-2023)
//   - Jan Philipp Drude (2026)
//
// For license details, see the LICENSE file in the project root.

// System Libs
using System;
using System.IO;
using System.Runtime.Serialization.Formatters.Binary;
// Rhino Libs
using Rhino;

namespace RobotComponents.Utils
{
    /// <summary>
    /// Represents serialization methods 
    /// </summary>
    /// <remarks>
    /// The methods use the BinaryFormatter. In .NET 9 and later the BinaryFormatter only works if the host
    /// enables it (Rhino 8 and Rhino 9 ship the compatibility package; Rhino 7 runs on .NET Framework, where it always works). Where it
    /// is unavailable the methods do not throw: serializing returns an empty array, deserializing returns
    /// null, and a message is written once to the Rhino command line. The data is then lost instead of
    /// the whole Grasshopper file failing to open or save.
    /// </remarks>
    public static class Serialization
    {
        private static bool _reportedUnsupported = false;

        /// <summary>
        /// Serializes a common object to a byte array. 
        /// Typically used for serializing robot meshes and data inside Goo classes.
        /// </summary>
        /// <param name="obj"> The common object. </param>
        /// <returns> The byte array. </returns>
        [Obsolete("This method is OBSOLETE and will be removed after it has been replaced with a modern standard. " +
            "The current approach is not recommended and is deprecated in .NET Core/.NET 8.0.", false)]
        public static byte[] ObjectToByteArray(object obj)
        {
            if (obj == null) { return null; }

            try
            {
                BinaryFormatter formatter = new BinaryFormatter();

                using (MemoryStream stream = new MemoryStream())
                {
                    formatter.Serialize(stream, obj);
                    return stream.ToArray();
                }
            }
            catch (Exception e) when (IsFormatterUnavailable(e))
            {
                ReportUnsupported(e);
                return new byte[0];
            }
        }

        /// <summary>
        /// Deserializes a byte array to a common object. 
        /// Typically used for deserializing robot meshes and data inside Goo classes.
        /// </summary>
        /// <param name="data"> The byte array. </param>
        /// <returns> The common object. </returns>
        [Obsolete("This method is OBSOLETE and will be removed after it has been replaced with a modern standard. " +
            "The current approach is not recommended and is deprecated in .NET Core/.NET 8.0.", false)]
        public static object ByteArrayToObject(byte[] data)
        {
            if (data == null) return null;
            if (data.Length == 0) return null; // Written by ObjectToByteArray where the BinaryFormatter was unavailable.

            try
            {
                BinaryFormatter formatter = new BinaryFormatter();
                formatter.Binder = new AllowedTypesSerializationBinder();

                using (MemoryStream stream = new MemoryStream(data))
                {
                    stream.Write(data, 0, data.Length);
                    stream.Seek(0, SeekOrigin.Begin);
                    return formatter.Deserialize(stream);
                }
            }
            catch (Exception e) when (IsFormatterUnavailable(e))
            {
                ReportUnsupported(e);
                return null;
            }
        }

        /// <summary>
        /// Returns true if the exception means that the runtime does not provide the BinaryFormatter
        /// (.NET 9 and later without the opt-in), as opposed to an error in the data itself.
        /// </summary>
        /// <param name="e"> The exception. </param>
        /// <returns> True if the BinaryFormatter is unavailable. </returns>
        private static bool IsFormatterUnavailable(Exception e)
        {
            return e is PlatformNotSupportedException || (e is NotSupportedException && e.Message.IndexOf("BinaryFormatter", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>
        /// Writes a message to the Rhino command line, once per session, that saved Robot Components data could not be (de)serialized.
        /// </summary>
        /// <param name="e"> The exception thrown by the runtime. </param>
        private static void ReportUnsupported(Exception e)
        {
            if (_reportedUnsupported) { return; }
            _reportedUnsupported = true;

            try
            {
                RhinoApp.WriteLine("Robot Components: this Rhino runtime does not support the BinaryFormatter. " +
                    "Internalised Robot Components data cannot be saved or restored in this session and will be empty. (" + e.Message + ")");
            }
            catch
            {
                // No Rhino available (e.g. unit tests): nothing to report to.
            }
        }
    }
}
