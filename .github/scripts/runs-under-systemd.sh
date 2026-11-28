#!/bin/bash
#
# The shipped unit, deploy/rendezvous.service, under a real systemd: installed
# as the README says, started, typed at over SSH with OpenSSH, restarted,
# stopped - and started once more with a configuration it must refuse.
#
# What the tests can not show: they play systemd's notification socket, but
# whether the hardening of the unit leaves the service everything it needs,
# whether StateDirectory= really keeps the host key, and whether journald
# really reads the severity of a line, only systemd can say.
#
# Needs a machine whose PID 1 is systemd, and sudo - GitHub's ubuntu-latest
# runner, or any Linux box. Run it from the repository root.

set -euo pipefail

unit=rendezvous
work=${RUNNER_TEMP:-$(mktemp -d)}
dropins=/etc/systemd/system/$unit.service.d

fail() {
    echo "::error::$*"
    echo "--- the journal of the unit"
    sudo journalctl -u "$unit" --no-pager -o short-precise | tail -n 80
    exit 1
}

state() { systemctl show "$unit" -p "$1" --value; }

#region Installed as the README says

dotnet publish RendezvousService/RendezvousService.csproj --configuration Release --output "$work/publish"

sudo mkdir -p /opt/rendezvous
sudo cp -r "$work/publish/." /opt/rendezvous/
sudo cp deploy/rendezvous.service /etc/systemd/system/

# Where the apphost finds the runtime. ProtectHome=yes hides everything below
# /home from the service, so a runtime installed there could never be found -
# that would be the runner's setup failing, not the unit, and is said so.
dotnet_root=$(dirname "$(readlink -f "$(command -v dotnet)")")
case "$dotnet_root" in
    /home/*|/root/*) fail "dotnet is installed in $dotnet_root, which ProtectHome=yes hides from the service" ;;
esac

# A key to sign in to the command line with.
rm -f "$work/id_ed25519" "$work/id_ed25519.pub"
ssh-keygen -q -t ed25519 -N '' -C ci@runner -f "$work/id_ed25519"

sudo mkdir -p "$dropins"
printf '[Service]\nEnvironment=DOTNET_ROOT=%s\nEnvironment="SSH__AuthorizedKeys__0=%s"\n' \
       "$dotnet_root" "$(cat "$work/id_ed25519.pub")" | sudo tee "$dropins/ci.conf" > /dev/null
sudo systemctl daemon-reload

#endregion

#region 'systemctl start' returns once the service is ready

sudo systemctl start "$unit" || fail "The unit did not start."

[ "$(state ActiveState)" = active ] || fail "The unit is $(state ActiveState) after 'systemctl start', not active."

# Type=notify: start returned on READY=1, so both ports must listen right now -
# no waiting, no retrying.
timeout 5 bash -c '</dev/tcp/127.0.0.1/8500'  || fail "The control port did not listen when 'systemctl start' returned."
timeout 5 bash -c '</dev/tcp/127.0.0.1/28500' || fail "The SSH port did not listen when 'systemctl start' returned."

echo "started: $(state MainPID), $(state ActiveState)/$(state SubState)"

#endregion

#region The command line over SSH, with OpenSSH

ssh_into() {
    timeout 30 ssh -tt -i "$work/id_ed25519" \
                   -o StrictHostKeyChecking=accept-new -o UserKnownHostsFile="$work/known_hosts" \
                   -o BatchMode=yes -p 28500 ci@127.0.0.1 2>&1
}

said=$(printf 'status\rwho\rquit\r' | ssh_into) || true
echo "$said" | sed -E 's/\x1b\[[0-9;?]*[A-Za-z]//g; s/\r//g' | grep -v '^\s*$'

grep -q "signed in as 'ci'"                     <<< "$said" || fail "Signing in over SSH did not get the command line."
grep -q "Control endpoint    127.0.0.1:8500"    <<< "$said" || fail "'status' did not answer over SSH."
grep -q "ci from 127.0.0.1"                     <<< "$said" || fail "'who' did not name the session over SSH."

[ "$(state ActiveState)" = active ] || fail "'quit' over SSH must leave the session, not stop the service."

#endregion

#region The host key outlives a restart

fingerprint() { ssh-keyscan -p 28500 -t ed25519 127.0.0.1 2>/dev/null | ssh-keygen -lf - | awk '{ print $2 }'; }

before=$(fingerprint)
sudo systemctl restart "$unit" || fail "The unit did not restart."
after=$(fingerprint)

echo "host key before the restart: $before, after: $after"

[ -n "$before" ] && [ "$before" = "$after" ] || fail "The SSH host key changed with the restart: StateDirectory= did not keep it."

#endregion

#region A stop is not a failure

sudo systemctl stop "$unit"

[ "$(state Result)" = success ] || fail "The unit stopped with Result=$(state Result): a stop is not a failure."

#endregion

#region A refused configuration fails the unit, and is not restarted

printf '[Service]\nEnvironment=Rendezvous__MinDataPort=70000\n' | sudo tee "$dropins/refused.conf" > /dev/null
sudo systemctl daemon-reload
sudo systemctl reset-failed "$unit" 2>/dev/null || true

if sudo systemctl start "$unit"; then
    fail "The unit started with a data port of 70000."
fi

# Longer than RestartSec=5s: had Restart=on-failure not been stopped by
# RestartPreventExitStatus=1, it would have restarted by now.
sleep 8

echo "refused: Result=$(state Result), ExecMainStatus=$(state ExecMainStatus), NRestarts=$(state NRestarts)"

[ "$(state ExecMainStatus)" = 1 ] || fail "A refused configuration must end with exit code 1, not $(state ExecMainStatus)."
[ "$(state NRestarts)"      = 0 ] || fail "A refused configuration was restarted $(state NRestarts) time(s): restarting changes nothing about it."

# The journal's severity, as the console logger wrote it in the systemd format.
sudo journalctl -u "$unit" -p crit -o cat --no-pager | grep -q "Invalid configuration" \
    || fail "The refused configuration is not in the journal at priority crit."

sudo rm -f "$dropins/refused.conf"
sudo systemctl daemon-reload

#endregion

echo "The unit works as shipped."
