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

using org.GraphDefined.Vanaheimr.CLI;

#endregion

namespace org.GraphDefined.Vanaheimr.Rendezvous.Service
{

    /// <summary>
    /// What every command of the rendezvous service has in common: a name that
    /// Tab completes, and a line in 'help'.
    /// </summary>
    /// <param name="CLI">The command line it is typed at.</param>
    /// <param name="Name">What is typed for it.</param>
    /// <param name="Synopsis">Its arguments, as 'help' shows them.</param>
    /// <param name="Description">What it does, as 'help' says it.</param>
    public abstract class ARendezvousCommand(RendezvousCLI  CLI,
                                             String         Name,
                                             String         Synopsis,
                                             String         Description) : ACLICommand<RendezvousCLI>(CLI)
    {

        /// <summary>
        /// What is typed for this command.
        /// </summary>
        public String Name { get; } = Name;

        /// <summary>
        /// The name while it is being typed, and what may follow it after that.
        /// </summary>
        /// <remarks>
        /// A suggestion is the whole line, not the word: Tab puts it in place of
        /// everything typed so far.
        /// </remarks>
        /// <param name="Arguments">What was typed so far, in words.</param>
        public override IEnumerable<SuggestionResponse> Suggest(String[] Arguments)
        {

            if (Arguments.Length == 0)
                return [];

            if (!Name.Equals(Arguments[0], StringComparison.OrdinalIgnoreCase))
                return Arguments.Length == 1 && Name.StartsWith(Arguments[0], StringComparison.OrdinalIgnoreCase)
                           ? [ SuggestionResponse.CommandCompleted(Name) ]
                           : [];

            // The name, whole: what may come next - or the name, completed, where
            // nothing can.
            if (Arguments.Length == 1)
            {

                var next = Values(Arguments).ToArray();

                return next.Length > 0
                           ? next.Select(value => SuggestionResponse.ParameterPrefix(Line([ Name, value ])))
                           : [ SuggestionResponse.CommandCompleted(Name) ];

            }

            // A word after it, being typed: what it may become.
            var typed = Arguments[^1];

            return Values(Arguments).
                       Where (value => value.StartsWith(typed, StringComparison.OrdinalIgnoreCase)).
                       Select(value => value.Equals(typed, StringComparison.OrdinalIgnoreCase)
                                           ? SuggestionResponse.ParameterCompleted(Line([ .. Arguments[..^1], value ]))
                                           : SuggestionResponse.ParameterPrefix   (Line([ .. Arguments[..^1], value ])));

        }

        /// <summary>
        /// What the word being typed - or the next one - may be: nothing, unless a
        /// command knows better.
        /// </summary>
        /// <param name="Arguments">What was typed so far, in words, the name first.</param>
        protected virtual IEnumerable<String> Values(String[] Arguments)
            => [];

        /// <summary>
        /// The given words as one line, quoted where a word needs it.
        /// </summary>
        private static String Line(IEnumerable<String> Words)
            => org.GraphDefined.Vanaheimr.CLI.CLI.ToCommandLine(Words);

        /// <summary>
        /// The line of this command in 'help'.
        /// </summary>
        public override String Help()
            => $"{Name}{(Synopsis.Length > 0 ? " " + Synopsis : "")} - {Description}";

    }

}
