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

using System.Collections.Concurrent;

#endregion

namespace org.GraphDefined.Vanaheimr.Rendezvous.Service
{

    /// <summary>
    /// One command line being typed at: the console, or a session over SSH.
    /// </summary>
    /// <param name="Id">The session's id: "console", or the connection's.</param>
    /// <param name="Who">Who is typing: "console", or the login over SSH.</param>
    /// <param name="From">Where from: "local", or the peer's address.</param>
    /// <param name="Key">The fingerprint of the key it signed in with, if one.</param>
    /// <param name="Since">When it began.</param>
    public sealed record CommandLineSession(String          Id,
                                            String          Who,
                                            String          From,
                                            String?         Key,
                                            DateTimeOffset  Since);


    /// <summary>
    /// Every command line being typed at right now - for 'who'.
    /// </summary>
    public sealed class CommandLineSessions
    {

        private readonly ConcurrentDictionary<String, CommandLineSession> sessions = new ();

        /// <summary>
        /// The command lines being typed at now, the oldest first.
        /// </summary>
        public IReadOnlyList<CommandLineSession> All
            => [.. sessions.Values.OrderBy(session => session.Since)];

        /// <summary>
        /// A command line begins.
        /// </summary>
        /// <param name="Session">The command line.</param>
        public void Began(CommandLineSession Session)
            => sessions[Session.Id] = Session;

        /// <summary>
        /// A command line ended.
        /// </summary>
        /// <param name="Id">Its id.</param>
        public void Ended(String Id)
            => sessions.TryRemove(Id, out _);

    }

}
