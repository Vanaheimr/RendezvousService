# Working on RendezvousService

RendezvousService is the thin application around a TCP rendezvous library: a
.NET 11 generic host with its configuration, a command line at the console and
over SSH, and a systemd unit. The library itself is `Hermod/Rendezvous`, in the
submodule `libs/Hermod`. What the program does and how it is used is in
[README.md](README.md). Use English for code, comments, documentation, log
messages and commit messages; German with the maintainer unless asked otherwise.

## Find the right file

| Area | Where |
| --- | --- |
| Start, exit codes, console or not | `RendezvousService/Program.cs` |
| Everything registered in the host | `RendezvousService/Hosting/RendezvousServiceCollectionExtensions.cs` |
| The control endpoint and the SSH server as hosted services | `RendezvousService/Hosting/` |
| Command line switches, SSH options, validators | `RendezvousService/Configuration/` |
| The interactive command line, one file per command in `Commands/` | `RendezvousService/CommandLine/` |
| Defaults that ship | `RendezvousService/appsettings.json` |
| The systemd unit | `deploy/rendezvous.service` |
| Tests of the application | `RendezvousServiceTests/` |
| CI on the pinned submodules, nightly on their `master` | `.github/workflows/` |
| The unit under a real systemd | `.github/scripts/runs-under-systemd.sh` |

## Where a change belongs

- The control protocol, keys and signatures, sessions, relaying, timeouts and
  `RendezvousOptions` are the library's. Change them in
  [Hermod](https://github.com/Vanaheimr/Hermod), with their tests in
  `HermodTests/Rendezvous`, where changes land by pull request. Then move the
  pin here. The same goes for the SSH server (Hermod) and the line editor,
  Tab and history ([Styx](https://github.com/Vanaheimr/Styx)).
- Whatever needs a framework - `IHostedService`, `IOptions`, the configuration
  binder - belongs here. The library sees none of it, and must not.
- `Directory.Build.props` is byte-identical in this repository, Hermod and Styx.
  Do not specialise it.

## Build and test

You need the .NET 11 SDK and the submodules (`git submodule update --init`).

```sh
dotnet build RendezvousServiceTests/RendezvousServiceTests.csproj --configuration Release
dotnet test RendezvousServiceTests/RendezvousServiceTests.csproj --configuration Release --no-build
```

- The tests take seconds, the first build of Hermod minutes. Building
  `RendezvousService.slnx` also builds `HermodTests` and `StyxTests`, which you
  rarely need.
- Run one test class with `--filter "FullyQualifiedName~SSHCommandLineTests"`.
- The service project treats warnings as errors.
- CI runs on Windows and Debian 13, and **a skipped test fails it**. Where a
  platform lacks something, assert what is true there instead of skipping, as
  `SystemdIsToldWhenTheServiceIsReadyAndWhenItStops` does.
- The systemd job needs systemd as PID 1. It runs on GitHub's Ubuntu runner, not
  in a container. Change the unit and the script together.
- No test reaches the prompt at the console, because it needs a terminal. After
  a change to `LocalConsole` or `SharedConsole`, try it by hand.

## Rules to keep

- **Register in `AddRendezvousService`, not in `Program.cs`.** The tests compose
  the host through it, so what is registered elsewhere is not tested.
- **Order matters there.** Hosted services start in the order they are added,
  and `READY=1` must not reach systemd before both ports listen.
- **A mistake in the configuration is not a crash.** It ends the process with
  exit code 1 and one `Invalid configuration: ...` line per problem, without a
  stack trace. The unit relies on it: `RestartPreventExitStatus=1`. New options
  get a validator that reports every problem at once, and `Program.cs` reads
  them in the same `try`.
- **Build configuration keys with `nameof`.** The binder silently ignores a key
  that names no property.
- **The console belongs to the prompt while there is one.** Log through
  `ILogger`; a bare `Console.WriteLine` lands in a half-typed command.
- **A command asks the `RendezvousManager`** and is never a second
  implementation. A new one derives from `ARendezvousCommand`, takes a
  `RendezvousCLI` in its constructor and is found by that alone. A suggestion
  for Tab is the whole line, not the next word.
- **SSH serves the command line and nothing else**: on the loopback by default,
  with keys only. Whoever signs in may close every rendezvous.
- **State goes into `StateDirectory.Path`.** Under systemd it is the only place
  the service may write to.

## Write tests

- Add a test that fails without the change, and see it fail.
- Listen on port 0 on the loopback. Switch SSH off (`SSH:Enabled` = `false`) in
  a test that is not about it, and give one that is a `SSH:HostKeyFile` in a
  temporary directory. Otherwise it writes a host key next to the tests.
- What only a process can show - exit codes, signals, the working directory -
  is in `ProgramTests`, with a timeout on every wait.
- The library's tests stay in Hermod. Do not repeat them here.

## Move the pins

- The gitlinks under `libs/` are what CI builds. Move them on purpose, in a
  commit of their own, to a commit that is green in that repository's own CI.
- The URLs in `.gitmodules` are relative, so a clone from a mirror fetches the
  submodules from that mirror. A pinned commit has to be on every mirror first.
- Hermod and Styx reference other repositories by relative path. When one of
  them needs a new sibling, it becomes a submodule beside them under `libs/`,
  as MetrologicalCBOR.NET (for Styx) and TOTP.NET (for Hermod) did. Without it
  the build fails on missing types, not on the missing project. Add it to
  `BuildProvenance.BuiltFrom()` too; a test compares that with `.gitmodules`.
- Red nightly and green CI means that a library changed underneath. That is a
  finding, not a flaky run.

## Style

Follow the code around you: framework type names (`String`, `Int32`,
`Boolean`), parameters in PascalCase, aligned columns, `#region` blocks and XML
documentation on public members, one type per file. New files start with the
Apache 2.0 header of the existing ones. A test is named as a sentence saying
what must hold. A comment says why, not what, and claims only what was checked.

## Prepare the change

- Update [README.md](README.md) when behaviour, settings or commands change. It
  names the number of tests in two places, the introduction and *Tests*.
- The subject of a commit is a sentence that says what is true now. The body
  says why, and which checks ran and which did not.
- Commits are GPG-signed. Never bypass signing; if the key is locked, ask.
- Commit and push only when the maintainer asks. A push goes to all three
  remotes, `origin`, `git1` and `git2`, each checked as a fast-forward first.
- Commands handed to the maintainer have to run in Windows PowerShell 5.1: no
  `&&` or `||`, Windows paths, and `git -C "D:\..."` instead of `cd`.
