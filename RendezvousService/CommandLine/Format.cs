/*
 * Copyright (c) 2010-2026 GraphDefined GmbH <achim.friedland@graphdefined.com>
 * This file is part of Vanaheimr RendezvousService <https://www.github.com/Vanaheimr/RendezvousService>
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

#region Usings

using System.Globalization;

#endregion

namespace org.GraphDefined.Vanaheimr.Rendezvous.Service
{

    /// <summary>
    /// How the command line writes what it shows: durations and byte counts.
    /// </summary>
    public static class Format
    {

        /// <summary>
        /// A duration as somebody says it: "45s", "3m 12s", "2h 05m", "3d 04h".
        /// </summary>
        /// <param name="Duration">A duration; a negative one counts as zero.</param>
        public static String Duration(TimeSpan Duration)
        {

            if (Duration < TimeSpan.Zero)
                Duration = TimeSpan.Zero;

            return Duration.TotalSeconds < 60 ? $"{(Int32) Duration.TotalSeconds}s"
                 : Duration.TotalMinutes < 60 ? $"{(Int32) Duration.TotalMinutes}m {Duration.Seconds:00}s"
                 : Duration.TotalHours   < 24 ? $"{(Int32) Duration.TotalHours}h {Duration.Minutes:00}m"
                 :                              $"{(Int32) Duration.TotalDays}d {Duration.Hours:00}h";

        }

        /// <summary>
        /// A number of bytes as somebody reads it: "512 B", "1.5 KiB", "3.2 MiB".
        /// </summary>
        /// <param name="Bytes">A number of bytes.</param>
        public static String Bytes(Int64 Bytes)
        {

            String[] units = [ "B", "KiB", "MiB", "GiB", "TiB" ];

            var value = (Double) Bytes;
            var unit  = 0;

            while (value >= 1024 && unit < units.Length - 1)
            {
                value /= 1024;
                unit++;
            }

            return unit == 0
                       ? $"{Bytes} B"
                       : String.Create(CultureInfo.InvariantCulture, $"{value:0.0} {units[unit]}");

        }

    }

}
