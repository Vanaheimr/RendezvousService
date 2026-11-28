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

using Microsoft.Extensions.Options;

using org.GraphDefined.Vanaheimr.Hermod;
using org.GraphDefined.Vanaheimr.Hermod.SSH;

#endregion

namespace org.GraphDefined.Vanaheimr.Rendezvous.Service
{

    /// <summary>
    /// Validates the configuration of the command line over SSH during startup,
    /// every problem at once - as the rendezvous configuration is validated.
    /// </summary>
    public sealed class SSHOptionsValidator : IValidateOptions<SSHOptions>
    {

        /// <summary>
        /// Validate the given configuration of the command line over SSH.
        /// </summary>
        /// <param name="Name">The name of the options instance.</param>
        /// <param name="Options">The configuration of the command line over SSH.</param>
        public ValidateOptionsResult Validate(String? Name, SSHOptions Options)
        {

            // Switched off, nothing of it is used, so nothing of it can be wrong.
            if (!Options.Enabled)
                return ValidateOptionsResult.Success;

            var errors = new List<String>();

            if (!IPAddress.TryParse(Options.Address ?? "", out _))
                errors.Add($"{SSHOptions.SectionName}:{nameof(SSHOptions.Address)} '{Options.Address}' is not an IP address!");

            for (var i = 0; i < Options.AuthorizedKeys.Count; i++)
                if (!AuthorizedKeysFile.TryParseLine(Options.AuthorizedKeys[i] ?? "", out _))
                    errors.Add($"{SSHOptions.SectionName}:{nameof(SSHOptions.AuthorizedKeys)}:{i} is not an authorized_keys line: '{Options.AuthorizedKeys[i]}'!");

            if (Options.AuthorizedKeysFile is String file && !File.Exists(file))
                errors.Add($"{SSHOptions.SectionName}:{nameof(SSHOptions.AuthorizedKeysFile)} '{file}' does not exist!");

            return errors.Count > 0
                       ? ValidateOptionsResult.Fail(errors)
                       : ValidateOptionsResult.Success;

        }

    }

}
