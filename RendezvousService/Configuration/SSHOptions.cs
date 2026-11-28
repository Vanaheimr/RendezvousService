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

using org.GraphDefined.Vanaheimr.Hermod;

#endregion

namespace org.GraphDefined.Vanaheimr.Rendezvous.Service
{

    /// <summary>
    /// The command line of the service over SSH: where it listens, the key it
    /// says who it is with, and the keys that may sign in.
    ///
    /// The section 'SSH' of appsettings.json, as the section 'Rendezvous' is the
    /// library's: this one is the application's alone.
    /// </summary>
    public sealed class SSHOptions
    {

        #region Data

        /// <summary>
        /// The name of the configuration section.
        /// </summary>
        public const String  SectionName         = "SSH";

        /// <summary>
        /// Twenty thousand above the default control port, as the command line of
        /// every *CLI program is twenty thousand above its own first port.
        /// </summary>
        public const UInt16  DefaultPort         = 28500;

        /// <summary>
        /// The name of the host key file, within the state directory unless
        /// <see cref="HostKeyFile"/> says otherwise.
        /// </summary>
        public const String  HostKeyFileName     = "ssh_host_ed25519_key";

        #endregion

        #region Properties

        /// <summary>
        /// Whether the command line is served over SSH at all.
        /// </summary>
        public Boolean       Enabled             { get; set; } = true;

        /// <summary>
        /// The address the SSH server listens on. The loopback by default: the
        /// command line can close every rendezvous there is.
        /// </summary>
        public String        Address             { get; set; } = "127.0.0.1";

        /// <summary>
        /// The TCP port the SSH server listens on; 0 for any free one.
        /// </summary>
        public IPPort        Port                { get; set; } = IPPort.Parse(DefaultPort);

        /// <summary>
        /// The private host key, in the OpenSSH format; made there at the first
        /// start. Null for <see cref="HostKeyFileName"/> in the state directory.
        /// </summary>
        public String?       HostKeyFile         { get; set; }

        /// <summary>
        /// The public keys that may sign in, one authorized_keys line each:
        /// "ssh-ed25519 AAAA... achim@laptop". Whoever signs in with one of them
        /// may do everything the command line can.
        /// </summary>
        public List<String>  AuthorizedKeys      { get; set; } = [];

        /// <summary>
        /// An authorized_keys file whose keys may sign in as well, read at the start.
        /// </summary>
        public String?       AuthorizedKeysFile  { get; set; }

        #endregion

    }

}
