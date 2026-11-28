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

using System.Text;

using org.GraphDefined.Vanaheimr.CLI;
using org.GraphDefined.Vanaheimr.Hermod.Rendezvous;

#endregion

namespace org.GraphDefined.Vanaheimr.Rendezvous.Service
{

    /// <summary>
    /// The command line of the rendezvous service: Styx's, with Tab, the history
    /// and the log above the line being typed - at the console where there is
    /// one, and over SSH.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Commands are not listed anywhere: anything in this assembly that
    /// implements ICLICommand and can be built from a RendezvousCLI is one. A new
    /// command is a new file in CommandLine/Commands and nothing else.
    /// </para>
    /// <para>
    /// A command asks the RendezvousManager, as the control endpoint does, as a
    /// trusted caller within the process: whoever can type here has the process
    /// at the console, or one of the keys SSH lets in. It is a second way of
    /// asking for the same thing, never an implementation of its own.
    /// </para>
    /// <para>
    /// Not "CLI": inside org.GraphDefined.Vanaheimr that name is Styx's namespace.
    /// </para>
    /// </remarks>
    public class RendezvousCLI : org.GraphDefined.Vanaheimr.CLI.CLI
    {

        #region Data

        /// <summary>
        /// The prompt.
        /// </summary>
        public const String Prompt = "rendezvous> ";

        /// <summary>
        /// The directory below the state directory the histories are kept in.
        /// </summary>
        public const String HistoryDirectory = "history";

        #endregion

        #region Properties

        /// <summary>
        /// The rendezvous these commands are about.
        /// </summary>
        public RendezvousManager    Manager    { get; }

        /// <summary>
        /// The configuration of the rendezvous service, as it is in effect.
        /// </summary>
        public RendezvousOptions    Options    { get; }

        /// <summary>
        /// Every command line being typed at right now.
        /// </summary>
        public CommandLineSessions  Sessions   { get; }

        /// <summary>
        /// This command line: who is typing, from where, since when.
        /// </summary>
        public CommandLineSession   Session    { get; }

        /// <summary>
        /// The clock, for how long a rendezvous has been open.
        /// </summary>
        public TimeProvider         TimeProvider  { get; }

        /// <summary>
        /// The control endpoint, for where it really listens - port 0 in the
        /// configuration is any free one. Null where there is none, as in a test.
        /// </summary>
        public ControlServer?       ControlServer { get; init; }

        /// <summary>
        /// Where the command line is served over SSH; null where it is not.
        /// </summary>
        public Func<String?>?       SSHEndPoint   { get; init; }

        #endregion

        #region Constructor(s)

        /// <summary>
        /// The command line at the console of this process.
        /// </summary>
        /// <param name="Manager">The rendezvous these commands are about.</param>
        /// <param name="Options">The configuration in effect.</param>
        /// <param name="Sessions">Every command line being typed at right now.</param>
        /// <param name="Session">This command line.</param>
        /// <param name="TimeProvider">The clock.</param>
        /// <param name="HistoryPath">Where its history is kept between starts; null for nowhere.</param>
        public RendezvousCLI(RendezvousManager    Manager,
                             RendezvousOptions    Options,
                             CommandLineSessions  Sessions,
                             CommandLineSession   Session,
                             TimeProvider         TimeProvider,
                             String?              HistoryPath)

            : base()

        {

            this.Manager       = Manager;
            this.Options       = Options;
            this.Sessions      = Sessions;
            this.Session       = Session;
            this.TimeProvider  = TimeProvider;

            RegisterCLIType(typeof(RendezvousCLI));

            if (HistoryPath is not null)
                KeepHistoryIn(new HistoryFile(HistoryPath));

        }

        /// <summary>
        /// The command line on the given terminal - a session over SSH.
        /// </summary>
        /// <param name="Terminal">What it is typed at and written on.</param>
        /// <param name="Manager">The rendezvous these commands are about.</param>
        /// <param name="Options">The configuration in effect.</param>
        /// <param name="Sessions">Every command line being typed at right now.</param>
        /// <param name="Session">This command line.</param>
        /// <param name="TimeProvider">The clock.</param>
        /// <param name="HistoryPath">Where its history is kept between sessions; null for nowhere.</param>
        public RendezvousCLI(ICLITerminal         Terminal,
                             RendezvousManager    Manager,
                             RendezvousOptions    Options,
                             CommandLineSessions  Sessions,
                             CommandLineSession   Session,
                             TimeProvider         TimeProvider,
                             String?              HistoryPath)

            : base(Terminal)

        {

            this.Manager       = Manager;
            this.Options       = Options;
            this.Sessions      = Sessions;
            this.Session       = Session;
            this.TimeProvider  = TimeProvider;

            RegisterCLIType(typeof(RendezvousCLI));

            if (HistoryPath is not null)
                KeepHistoryIn(new HistoryFile(HistoryPath));

        }

        #endregion


        #region HistoryPathOf(Who, StateDirectory = null)

        /// <summary>
        /// Where the history of whoever is typing is kept: one file per login
        /// in "history" below the given directory - the state directory unless
        /// said otherwise - and "@console" for the console.
        /// </summary>
        /// <remarks>
        /// A name is written as it is where it is lower-case letters, digits, '-'
        /// and '_', and every other character as %XX of its UTF-8 bytes: a login
        /// never climbs out of the directory, and two that differ only in case
        /// never share a file where the file system can not tell them apart.
        /// The console's "@console" is therefore no login's: an at sign of a login
        /// is written %40.
        /// </remarks>
        /// <param name="Who">The login, or null for the console.</param>
        /// <param name="StateDirectory">The directory "history" is in; the state directory when null.</param>
        public static String HistoryPathOf(String?  Who,
                                           String?  StateDirectory = null)
        {

            var directory = Path.Combine(StateDirectory ?? Service.StateDirectory.Path, HistoryDirectory);

            if (Who is null)
                return Path.Combine(directory, "@console");

            var name = new StringBuilder();

            foreach (var b in Encoding.UTF8.GetBytes(Who))
            {
                if (b is >= (Byte) 'a' and <= (Byte) 'z' or >= (Byte) '0' and <= (Byte) '9' or (Byte) '-' or (Byte) '_')
                    name.Append((Char) b);
                else
                    name.Append('%').Append(b.ToString("X2"));
            }

            return Path.Combine(directory, name.ToString());

        }

        #endregion

        #region (protected override) GetPrompt()

        /// <summary>
        /// What stands in front of the command being typed.
        /// </summary>
        protected override String GetPrompt()
            => Prompt;

        #endregion

    }

}
