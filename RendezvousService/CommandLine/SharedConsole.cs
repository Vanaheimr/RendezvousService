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

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;

#endregion

namespace org.GraphDefined.Vanaheimr.Rendezvous.Service
{

    /// <summary>
    /// The console, shared by the log and the command line at it.
    /// </summary>
    /// <remarks>
    /// Two things write on one screen: the command line, and the log from
    /// whichever thread did the thing it reports. The console logger of .NET
    /// writes from a thread of its own, and half an entry in the middle of a
    /// half-typed command costs both. So while a prompt stands, an entry asks the
    /// command line for the screen instead - which takes the half-typed line off,
    /// lets the entry be written whole, and puts the line back with the cursor
    /// where it was. Before and after that, entries take turns under a lock.
    /// </remarks>
    public sealed class SharedConsole
    {

        private readonly  Lock             padlock = new ();
        private volatile  Action<Action>?  writeBlock;

        /// <summary>
        /// From now on, write through the given command line's WriteBlock; null to
        /// write on the console directly again.
        /// </summary>
        /// <param name="WriteBlock">The WriteBlock of the command line at the console.</param>
        public void ShareWith(Action<Action>? WriteBlock)
            => writeBlock = WriteBlock;

        /// <summary>
        /// Write one block on the console, whole.
        /// </summary>
        /// <param name="Write">Whatever writes it, on System.Console.</param>
        public void Write(Action Write)
        {

            if (writeBlock is Action<Action> shared)
                shared(Write);

            else
                lock (padlock)
                {
                    Write();
                }

        }

    }


    /// <summary>
    /// The console log, written through the shared console.
    /// </summary>
    /// <remarks>
    /// In the format of the console logger's "simple" formatter, which is what
    /// the service logs in everywhere else: the level, the category and the event
    /// id on the first line, the message indented below it, the exception after.
    /// What is logged at all is still the logger factory's to decide, by the
    /// Logging section of the configuration.
    /// </remarks>
    /// <param name="Console">The shared console.</param>
    public sealed class SharedConsoleLoggerProvider(SharedConsole Console) : ILoggerProvider
    {

        public ILogger CreateLogger(String CategoryName)
            => new SharedConsoleLogger(CategoryName, Console);

        public void Dispose()
        { }

        private sealed class SharedConsoleLogger(String         Category,
                                                 SharedConsole  Console) : ILogger
        {

            private const String Indent = "      ";

            public IDisposable? BeginScope<TState>(TState State) where TState : notnull
                => null;

            public Boolean IsEnabled(LogLevel LogLevel)
                => LogLevel != LogLevel.None;

            public void Log<TState>(LogLevel                          LogLevel,
                                    EventId                           EventId,
                                    TState                            State,
                                    Exception?                        Exception,
                                    Func<TState, Exception?, String>  Formatter)
            {

                if (!IsEnabled(LogLevel))
                    return;

                var message = Formatter(State, Exception);

                if (message.Length == 0 && Exception is null)
                    return;

                var (level, color) = LogLevel switch {
                                         LogLevel.Trace        => ("trce", ConsoleColor.Gray),
                                         LogLevel.Debug        => ("dbug", ConsoleColor.Gray),
                                         LogLevel.Information  => ("info", ConsoleColor.DarkGreen),
                                         LogLevel.Warning      => ("warn", ConsoleColor.Yellow),
                                         LogLevel.Error        => ("fail", ConsoleColor.Red),
                                         _                     => ("crit", ConsoleColor.Red)
                                     };

                var text = $"{Category}[{EventId.Id}]{Environment.NewLine}" +
                           String.Join(Environment.NewLine,
                                       message.ReplaceLineEndings("\n").Split('\n').Select(line => Indent + line)) +
                           Environment.NewLine +
                           (Exception is not null
                                ? Exception.ToString() + Environment.NewLine
                                : "");

                Console.Write(() => {

                    System.Console.ForegroundColor = color;
                    System.Console.Write(level);
                    System.Console.ResetColor();
                    System.Console.Write(": " + text);

                });

            }

        }

    }


    /// <summary>
    /// Puts the console log on the shared console.
    /// </summary>
    public static class SharedConsoleLoggingExtensions
    {

        /// <summary>
        /// Log to the console through the given shared console, instead of with
        /// the console logger of .NET. Every other logger stays.
        /// </summary>
        /// <param name="Logging">The logging builder.</param>
        /// <param name="Console">The shared console.</param>
        public static ILoggingBuilder ShareConsoleWith(this ILoggingBuilder  Logging,
                                                       SharedConsole         Console)
        {

            foreach (var consoleLogger in Logging.Services.Where(service => service.ServiceType        == typeof(ILoggerProvider) &&
                                                                            service.ImplementationType == typeof(ConsoleLoggerProvider)).
                                                           ToArray())
                Logging.Services.Remove(consoleLogger);

            Logging.AddProvider(new SharedConsoleLoggerProvider(Console));

            return Logging;

        }

    }

}
