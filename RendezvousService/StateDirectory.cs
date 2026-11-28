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

namespace org.GraphDefined.Vanaheimr.Rendezvous.Service
{

    /// <summary>
    /// Where the service keeps what has to outlive a restart: the host key of
    /// its SSH server, and the history of its command lines.
    /// </summary>
    /// <remarks>
    /// Under systemd that is the directory StateDirectory= made, which systemd
    /// hands over in STATE_DIRECTORY: with DynamicUser=yes and
    /// ProtectSystem=strict it is the one place the service may write to, and it
    /// is the service's alone. Anywhere else - Visual Studio, 'dotnet run', a
    /// screen session - it is "state" next to the binary.
    /// </remarks>
    public static class StateDirectory
    {

        /// <summary>
        /// The name of the state directory next to the binary.
        /// </summary>
        public const String Name = "state";

        /// <summary>
        /// The state directory: the first of STATE_DIRECTORY, where systemd set
        /// it, and "state" next to the binary otherwise.
        /// </summary>
        public static String Path
        {
            get
            {

                // Several directories, separated by colons, where StateDirectory=
                // named several: the first is this service's own.
                var fromSystemd = Environment.GetEnvironmentVariable("STATE_DIRECTORY")?.
                                              Split(':', StringSplitOptions.RemoveEmptyEntries).
                                              FirstOrDefault();

                return fromSystemd ?? System.IO.Path.Combine(AppContext.BaseDirectory, Name);

            }
        }

    }

}
