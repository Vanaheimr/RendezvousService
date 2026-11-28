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

using Microsoft.Extensions.Logging.Abstractions;

using org.GraphDefined.Vanaheimr.CLI;
using org.GraphDefined.Vanaheimr.Hermod;
using org.GraphDefined.Vanaheimr.Hermod.Rendezvous;
using org.GraphDefined.Vanaheimr.Rendezvous.Service;

#endregion

namespace org.GraphDefined.Vanaheimr.RendezvousService.Tests
{

    /// <summary>
    /// Tests for the commands of the command line, typed at a terminal that
    /// goes nowhere: what they answer, and what they do to the rendezvous.
    ///
    /// The terminal itself - the console, or SSH - is SSHCommandLineTests'.
    /// </summary>
    [TestFixture]
    public class RendezvousCLITests
    {

        #region (private) Data

        private RendezvousManager    manager   = null!;
        private RendezvousOptions    options   = null!;
        private CommandLineSessions  sessions  = null!;
        private VT100Terminal        terminal  = null!;
        private RendezvousCLI        cli       = null!;

        #endregion

        #region SetUp() / TearDown()

        [SetUp]
        public void SetUp()
        {

            options   = new RendezvousOptions {
                            ControlAddress   = "127.0.0.1",
                            ControlPort      = IPPort.Parse(0),
                            DataAddress      = "127.0.0.1",
                            AutoMaintenance  = false
                        };

            manager   = new RendezvousManager(options, TimeProvider.System, NullLoggerFactory.Instance);
            sessions  = new CommandLineSessions();
            terminal  = new VT100Terminal((_, _) => ValueTask.CompletedTask);

            var session = new CommandLineSession("test", "tester", "here", null, TimeProvider.System.GetUtcNow());
            sessions.Began(session);

            cli       = new RendezvousCLI(terminal, manager, options, sessions, session, TimeProvider.System, HistoryPath: null);

        }

        [TearDown]
        public async Task TearDown()
        {
            cli.Dispose();
            await terminal.DisposeAsync();
            await manager.DisposeAsync();
        }

        #endregion


        [Test]
        public async Task NoRendezvousIsOpenAtFirst()
        {

            var answer = await cli.Execute("sessions");

            Assert.That(answer, Is.EqualTo(new[] { "No rendezvous is open." }));

        }

        [Test]
        public async Task ConnectOpensWhatSessionsShowsAndDisconnectCloses()
        {

            var opened = await cli.Execute("connect ? ? Interactive \"maintenance of CP001\"");

            Assert.Multiple(() => {
                Assert.That(opened,                  Has.Length.EqualTo(1));
                Assert.That(opened[0],               Does.StartWith("Opened: TCP/["));
                Assert.That(manager.Count,           Is.EqualTo(1));
            });

            var session = manager.Sessions.Single();
            var listed  = await cli.Execute("sessions");

            Assert.Multiple(() => {
                Assert.That(session.Ports,           Has.Count.EqualTo(2));
                Assert.That(session.Profile,         Is.EqualTo(TransferProfile.Interactive));
                Assert.That(session.Description,     Is.EqualTo("maintenance of CP001"));
                Assert.That(listed,                  Has.Length.EqualTo(2));
                Assert.That(listed[1],               Does.Contain($"TCP/[{String.Join(", ", session.Ports)}]").
                                                      And.Contain("Interactive").
                                                      And.Contain("maintenance of CP001"));
            });

            var closed = await cli.Execute($"disconnect {session.Ports[0]}");

            await session.Completion.WaitAsync(TimeSpan.FromSeconds(10));

            Assert.Multiple(() => {
                Assert.That(closed,                  Is.EqualTo(new[] { $"Closed: TCP/[{String.Join(", ", session.Ports)}]" }));
                Assert.That(manager.Count,           Is.Zero);
            });

        }

        [Test]
        public async Task ARendezvousOpenedHereSaysWhoOpenedIt()
        {

            // A rendezvous opened at the command line has no key to name it by,
            // so where nobody said what it is for, it says who opened it.
            await cli.Execute("connect ? ?");

            Assert.That(manager.Sessions.Single().Description,
                        Is.EqualTo("opened at the command line by tester"));

        }

        [Test]
        public async Task WhatTheProtocolRefusesIsRefusedInItsWords()
        {

            // One port is no rendezvous: the protocol's parser says so, not a
            // grammar of the command line's own.
            var answer = await cli.Execute("connect ?");

            Assert.Multiple(() => {
                Assert.That(answer,                  Has.Length.EqualTo(1));
                Assert.That(answer[0],               Does.StartWith("Refused: "));
                Assert.That(manager.Count,           Is.Zero);
            });

        }

        [Test]
        public async Task DisconnectOfAPortNoRendezvousHoldsIsRefused()
        {

            var answer = await cli.Execute("disconnect 1");

            Assert.That(answer.Single(), Does.StartWith("Refused: "));

        }

        [Test]
        public async Task KeysSaysWhichKeyExpiredAndWhichNeverDoes()
        {

            options.ControlKeys.Add(new ControlKeyOptions { Id = "expired", PublicKey = "x", NotAfter = DateTimeOffset.UtcNow.AddDays(-1) });
            options.ControlKeys.Add(new ControlKeyOptions { Id = "forever", PublicKey = "x", IsAdministrator = true });

            var answer = await cli.Execute("keys");

            Assert.Multiple(() => {
                Assert.That(answer,                  Has.Length.EqualTo(3));
                Assert.That(answer[1],               Does.Contain("expired").And.Contain("EXPIRED since"));
                Assert.That(answer[2],               Does.Contain("forever").And.Contain("administrator").And.Contain("never expires"));
            });

        }

        [Test]
        public async Task WhoNamesEveryCommandLineAndWhichOneIsYours()
        {

            sessions.Began(new CommandLineSession("other", "achim", "192.0.2.7:50000", "SHA256:abc", TimeProvider.System.GetUtcNow()));

            var answer = await cli.Execute("who");

            Assert.Multiple(() => {
                Assert.That(answer,                  Has.Length.EqualTo(2));
                Assert.That(answer,                  Has.Exactly(1).Contains("tester from here").And.EndsWith("(you)"));
                Assert.That(answer,                  Has.Exactly(1).Contains("achim from 192.0.2.7:50000").And.Contains("SHA256:abc"));
            });

        }

        [Test]
        public async Task TabCompletesTheCommandsAndThePortsOfDisconnect()
        {

            await cli.Execute("connect ? ?");

            var port            = manager.Sessions.Single().Ports[0].ToString();
            var commands        = await cli.Suggest("disc");
            var ports           = await cli.Suggest("disconnect ");

            Assert.Multiple(() => {
                Assert.That(commands.Select(suggestion => suggestion.Suggestion), Is.EqualTo(new[] { "disconnect" }));
                Assert.That(ports.   Select(suggestion => suggestion.Suggestion), Does.Contain($"disconnect {port}"),
                            "A suggestion is the whole line: Tab puts it in place of what was typed.");
            });

        }

        [Test]
        public async Task HelpListsEveryCommandOfTheService()
        {

            var answer = String.Join("\n", await cli.Execute("help"));

            Assert.That(new[] { SessionsCommand.CommandName, ConnectCommand.CommandName, DisconnectCommand.CommandName,
                                KeysCommand.CommandName,     WhoCommand.CommandName,     StatusCommand.CommandName },
                        Has.All.Matches<String>(name => answer.Contains($"{name} ", StringComparison.Ordinal)),
                        answer);

        }

        [Test]
        public void HistoryFilesNeverClimbOutOfTheirDirectory()
        {

            var directory = Path.GetDirectoryName(RendezvousCLI.HistoryPathOf(null))!;

            Assert.Multiple(() => {
                Assert.That(Path.GetDirectoryName(RendezvousCLI.HistoryPathOf("../../etc/passwd")), Is.EqualTo(directory));
                Assert.That(Path.GetFileName     (RendezvousCLI.HistoryPathOf("Achim")),            Is.EqualTo("%41chim"),
                            "Two logins that differ in case only must not share a file.");
                Assert.That(Path.GetFileName     (RendezvousCLI.HistoryPathOf("@console")),         Is.Not.EqualTo("@console"),
                            "No login may write the console's history.");
            });

        }

    }

}
