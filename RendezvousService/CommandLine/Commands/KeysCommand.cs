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
    /// 'keys': the control keys the control endpoint trusts, and until when.
    /// </summary>
    public sealed class KeysCommand(RendezvousCLI CLI)

        : ARendezvousCommand(CLI,
                             CommandName,
                             "",
                             "The control keys of the control endpoint: id, type, administrator or not, and until when they are valid.")

    {

        /// <summary>
        /// What is typed for this command.
        /// </summary>
        public const String CommandName = "keys";

        public override Task<String[]> Execute(String[]           Arguments,
                                               CancellationToken  CancellationToken)
        {

            var keys = cli.Options.ControlKeys;

            if (keys.Count == 0)
                return Task.FromResult<String[]>([ "No control key is configured: the control endpoint rejects every command." ]);

            var now = cli.TimeProvider.GetUtcNow();

            return Task.FromResult<String[]>([
                $"{keys.Count} control key(s), {cli.Options.RequiredSignatures} signature(s) required:",
                .. keys.Select(key =>
                       $"  {key.Id} {key.KeyType}" +
                       (key.IsAdministrator ? ", administrator" : "") +
                       (key.NotBefore is DateTimeOffset notBefore && notBefore > now
                            ? $", not valid before {notBefore:yyyy-MM-dd HH:mm:ss}Z"
                            : "") +
                       (key.NotAfter is DateTimeOffset notAfter
                            ? notAfter < now
                                  ? $", EXPIRED since {notAfter:yyyy-MM-dd HH:mm:ss}Z"
                                  : $", valid until {notAfter:yyyy-MM-dd HH:mm:ss}Z ({Format.Duration(notAfter - now)} left)"
                            : ", never expires") +
                       (key.Description is String description ? $": {description}" : ""))
            ]);

        }

    }

}
