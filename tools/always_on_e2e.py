"""The always-connected mode ("Всегда на связи", ServiceLib/V2pn/V2pnAlwaysOn*.cs) on a real V2pn with real cores.

Usage: python tools/always_on_e2e.py --app <build folder> --cores <folder with bin/> --ctl <v2pnctl.exe> [--only a,b] [--work <folder>]

Four local xray servers stand for two subscriptions: PL-1, PL-2 and DE-1 of "a", FI-1 of "b". A sandbox
(tools/sandbox.ps1, windows off the screen) is connected to PL-1 with the mode on. The test then kills servers, the core
and takes the port away, and measures what a person would notice: how long requests through the proxy fail. Nothing of
the V2pn in use is touched: own folder, own ports, no system proxy, processes stopped by their own ids or by the
sandbox's folder.

    country    PL-1 dies: PL-2, the same country.
    abroad     PL-2 dies too: DE-1, the same subscription.
    elsewhere  DE-1 dies too: FI-1, the other subscription.
    nothing    all dead for a minute: V2pn stays on and searching, and takes the first server that comes back.
    pins       a site is pinned to DE-1 and one to FI-1. DE-1 dies: the first gets another server, the connection itself and the
               other site stay where they are.
    core       the core is killed: it is back on the same server.
    port       another program holds V2pn's port: V2pn waits for it, does not switch off and does not hop.
    lists      the rule lists beside the core are replaced by ones without the list the route names, and the core is killed: V2pn
               downloads them again by itself and does not blame the servers. Downloads about 100 MB.
    crash      V2pn itself is killed: Windows starts it again (the task V2pnRevive), and one that was closed stays closed. Needs
               a published single-file build and a --work folder outside the temp folder and bin/: V2pn makes no task for a
               throwaway copy. The task is removed at the end; do not run it while the V2pn in use has the mode on. Run as
               administrator (CI does), V2pn has to come back as administrator.
    home       PL-1 is back: V2pn returns after it has answered twice. Takes about 14 minutes.

With --tun all of it in VPN mode: the names of the other servers must be found while the tunnel leads to a dead one.

Needs internet access (the check addresses of V2pn) and a name that resolves to 127.0.0.1 (sslip.io): V2pn does not take a
server on a loopback address for one it can move to.
"""

import argparse
import io
import json
import os
import socket
import sqlite3
import subprocess
import sys
import threading
import time
import urllib.request
import uuid

HERE = os.path.dirname(os.path.abspath(__file__))
HOST = "127-0-0-1.sslip.io"  # each server under a name of its own, so that nothing remembers the address of the next one
USER = str(uuid.uuid5(uuid.NAMESPACE_DNS, "v2pn-always-on"))
METHOD = "aes-256-gcm"  # Xray takes no VLESS without TLS on a public name
PORT = 27910
TASK = "V2pnRevive"
SERVERS = {  # id: (name, subscription, port)
    "9000000000000000001": ("🇵🇱 PL-1", "8000000000000000001", 27921),
    "9000000000000000002": ("🇵🇱 PL-2", "8000000000000000001", 27922),
    "9000000000000000003": ("🇩🇪 DE-1", "8000000000000000001", 27923),
    "9000000000000000004": ("🇫🇮 FI-1", "8000000000000000002", 27924),
}
NAME = {i: s[0].split()[1] for i, s in SERVERS.items()}
ID = {n: i for i, n in NAME.items()}
HIDDEN = subprocess.CREATE_NO_WINDOW if os.name == "nt" else 0

if isinstance(sys.stdout, io.TextIOWrapper):
    sys.stdout.reconfigure(encoding="utf-8")

failed = 0


def own_address():
    """This computer's address in its network; nothing is sent."""
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as s:
        s.connect(("192.0.2.1", 9))
        return s.getsockname()[0]


def check(ok, text):
    global failed
    print("  [%s] %s" % ("ok" if ok else "FAIL", text), flush=True)
    failed += 0 if ok else 1


def name_of(state):
    return NAME.get(str((state.get("server") or {}).get("id")))


class Servers:
    def __init__(self, xray, work, listen="127.0.0.1"):
        self.xray, self.work, self.listen, self.running = xray, work, listen, {}

    def start(self, name):
        port = SERVERS[ID[name]][2]
        path = os.path.join(self.work, "server-%s.json" % name)
        with open(path, "w", encoding="utf-8") as f:
            json.dump({
                "log": {"loglevel": "warning"},
                "inbounds": [{"listen": self.listen, "port": port, "protocol": "shadowsocks",
                              "settings": {"method": METHOD, "password": USER, "network": "tcp,udp"}}],
                "outbounds": [{"protocol": "freedom"}],
            }, f)
        self.running[name] = subprocess.Popen([self.xray, "run", "-c", path], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                                              creationflags=HIDDEN)

    def stop(self, *names):
        for name in names or list(self.running):
            process = self.running.pop(name, None)
            if process:
                process.kill()
                process.wait()


class Traffic(threading.Thread):
    """A program that uses the proxy all the time: the longest time it got nothing."""

    def __init__(self, url="http://www.gstatic.com/generate_204"):
        super().__init__(daemon=True)
        self.url = url
        self.last_ok = None
        self.gap = 0.0
        self.ok = self.bad = 0
        self.stopped = False

    def run(self):
        opener = urllib.request.build_opener(urllib.request.ProxyHandler({"http": "http://127.0.0.1:%d" % PORT}))
        while not self.stopped:
            try:
                with opener.open(self.url, timeout=3) as answer:
                    good = answer.status == 204
            except Exception:
                good = False
            now = time.monotonic()
            if good:
                if self.last_ok is not None:
                    self.gap = max(self.gap, now - self.last_ok)
                self.last_ok = now
                self.ok += 1
            else:
                self.bad += 1
            time.sleep(0.25)

    def reset(self):
        self.gap = 0.0

    def longest(self):
        return max(self.gap, time.monotonic() - (self.last_ok or time.monotonic()))


class App:
    def __init__(self, args, folder):
        self.args, self.dir = args, folder

    def sandbox(self, *more):
        subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", os.path.join(HERE, "sandbox.ps1"),
                        "-Dest", self.dir, *more], check=True, stdout=subprocess.DEVNULL, creationflags=HIDDEN)

    def ctl(self, *words):
        done = subprocess.run([self.args.ctl, "--instance", self.dir, "--json", *words], capture_output=True, creationflags=HIDDEN)
        try:
            return json.loads(done.stdout.decode("utf-8", "replace"))
        except ValueError:
            return {}

    def status(self):
        return self.ctl("status").get("data") or {}

    def where(self):
        return name_of(self.status())

    def wait(self, test, seconds):
        end = time.monotonic() + seconds
        while time.monotonic() < end:
            state = self.status()
            if state and test(state):
                return state
            time.sleep(0.5)
        return None

    def working_on(self, *names):
        return lambda s: name_of(s) in names and s.get("settled") \
            and (s.get("check") or {}).get("state") == "Available" and (s.get("alwaysOn") or {}).get("phase") == "watching"

    def pids(self, program):
        text = subprocess.run(["powershell", "-NoProfile", "-Command",
                               "Get-CimInstance Win32_Process -Filter \"Name='%s'\" | Where-Object { $_.ExecutablePath -like '%s\\*' "
                               "-and $_.CommandLine -cnotmatch 'configTest|server-' } | ForEach-Object { $_.ProcessId }" % (program, self.dir)],
                              capture_output=True, creationflags=HIDDEN).stdout.decode().split()
        return [int(pid) for pid in text]

    def core_pid(self):
        return next(iter(self.pids("xray.exe")), None)

    def starts(self):
        """How each V2pn was started: "...; as administrator; arguments: --revive"."""
        return [line.split("V2pn: ", 1)[1] for line in self.log("as administrator")]

    def log(self, what="always on"):
        folder = os.path.join(self.dir, "guiLogs")
        lines = []
        for name in sorted(f for f in os.listdir(folder) if f[:2] == "20"):
            with open(os.path.join(folder, name), encoding="utf-8", errors="replace") as f:
                lines += [line.rstrip() for line in f if what in line]
        return lines


def prepare(app, args, servers):
    app.sandbox("-From", args.app, "-Port", str(PORT), "-CoresFrom", args.cores, "-Control")
    # The first start makes the database.
    app.sandbox("-Launch")
    if not app.wait(lambda s: "connected" in s, 60):
        sys.exit("The sandbox did not start.")
    app.sandbox("-Stop")
    # Behind the tunnel a core sends from the network card, and from there 127.0.0.1 is out of reach.
    host = HOST.replace("127-0-0-1", own_address().replace(".", "-")) if args.tun else HOST
    db = sqlite3.connect(os.path.join(app.dir, "guiConfigs", "guiNDB.db"))
    for index, sub in enumerate(sorted({s[1] for s in SERVERS.values()})):
        db.execute("insert into SubItem (Id, Remarks, Url, Enabled, Sort, AutoUpdateInterval, UpdateTime) values (?,?,?,0,?,0,0)",
                   (sub, "Test %s" % "ab"[index], "", index))
    for index, (name, sub, port) in SERVERS.items():
        db.execute("insert into ProfileItem (IndexId, ConfigType, ConfigVersion, Subid, IsSub, Remarks, Address, Port, Password, Username, Id, "
                   "Network, StreamSecurity, Security, ProtoExtra, DisplayLog) values (?,3,4,?,1,?,?,?,?,'',?,'raw','','none',?,1)",
                   (index, sub, name, "%s.%s" % (NAME[index].lower(), host), port, USER, USER, json.dumps({"SsMethod": METHOD})))
    db.commit()
    db.close()
    path = os.path.join(app.dir, "guiConfigs", "guiNConfig.json")
    with open(path, encoding="utf-8-sig") as f:
        config = json.load(f)
    config["IndexId"] = ID["PL-1"]
    config["SystemProxyItem"]["SysProxyType"] = 2  # only the local port: the system proxy stays as it is
    config["V2pnAlwaysOnItem"] = {"Enabled": True, "KeepAwake": True, "ReturnHome": True}
    config["UiItem"]["V2pnOnboarded"] = True
    if "pins" in args.only.split(","):
        config["RoutingBasicItem"]["V2pnPins"] = [
            {"Id": "one", "Name": "One", "Enabled": True, "Sites": ["cp.cloudflare.com"], "ServerId": ID["DE-1"], "ServerName": SERVERS[ID["DE-1"]][0]},
            {"Id": "two", "Name": "Two", "Enabled": True, "Sites": ["connectivitycheck.gstatic.com"], "ServerId": ID["FI-1"], "ServerName": SERVERS[ID["FI-1"]][0]}]
    if args.tun:
        config["TunModeItem"]["EnableTun"] = True
    with open(path, "w", encoding="utf-8") as f:
        json.dump(config, f, ensure_ascii=False, indent=2)
    # Here, not earlier: in VPN mode they run from the sandbox's folder, and stopping the sandbox stopped them.
    for name in ID:
        servers.start(name)
    app.sandbox("-Launch")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--app", required=True)
    parser.add_argument("--cores", required=True)
    parser.add_argument("--ctl", required=True)
    parser.add_argument("--work", default=os.path.join(os.environ.get("TEMP", "/tmp"), "v2pn-always-on"))
    parser.add_argument("--only", default="country,abroad,elsewhere,nothing,core,port")
    parser.add_argument("--tun", action="store_true", help="VPN mode: needs administrator rights and takes over this computer's traffic; for CI")
    parser.add_argument("--keep", action="store_true", help="leave the sandbox and the servers running at the end")
    args = parser.parse_args()
    args.app, args.cores, args.ctl, args.work = (os.path.abspath(p) for p in (args.app, args.cores, args.ctl, args.work))
    only = args.only.split(",")
    os.makedirs(args.work, exist_ok=True)
    app = App(args, os.path.join(args.work, "app"))
    # In VPN mode what the servers themselves send must go past the tunnel, or it would come back to them. V2pn lets the
    # programs in the folder of its own core past it.
    servers = Servers(os.path.join(app.dir if args.tun else args.cores, "bin", "xray", "xray.exe"), args.work, "0.0.0.0" if args.tun else "127.0.0.1")
    traffic = Traffic()
    try:
        prepare(app, args, servers)
        state = app.wait(app.working_on("PL-1"), 60)
        check(state is not None, "connected to PL-1, the mode watches")
        if state is None:
            print(json.dumps(app.status(), ensure_ascii=False, indent=1))
            for url in ("http://www.gstatic.com/generate_204", "https://api.github.com/zen"):
                answer = subprocess.run(["curl", "-s", "--max-time", "8", "-o", os.devnull, "-w", "%{http_code} %{remote_ip} %{time_total}", url],
                                        capture_output=True, creationflags=HIDDEN).stdout.decode()
                print("       without the proxy, %s: %s" % (url, answer))
            sys.exit(1)
        if args.tun:
            check(state.get("mode") == "vpn", "in VPN mode (%s)" % state.get("mode"))
        traffic.start()
        time.sleep(3)

        def moves(title, kill, to, limit=90):
            print(title)
            traffic.reset()
            servers.stop(*kill)
            found = app.wait(app.working_on(*to), limit)
            time.sleep(2)
            check(found is not None, "now on %s" % app.where())
            check(traffic.longest() < 75, "requests through the proxy failed for %.0f s" % traffic.longest())

        if "pins" in only:
            print("pins: DE-1, the server of one pinned site, dies")
            one, two = Traffic("http://cp.cloudflare.com/generate_204"), Traffic("http://connectivitycheck.gstatic.com/generate_204")
            one.start()
            two.start()
            # A fresh core lets its routes settle first; and nothing is to happen while all is well.
            time.sleep(45)
            check(app.status()["alwaysOn"]["routes"] == [], "both sites go through their own servers")
            check(min(one.ok, two.ok) > 20 and max(one.longest(), two.longest()) < 5, "and answer (%d and %d times)" % (one.ok, two.ok))
            for each in (traffic, one, two):
                each.reset()
            servers.stop("DE-1")
            began = time.monotonic()
            state = app.wait(lambda s: s["alwaysOn"]["routes"] and app.working_on("PL-1")(s), 120)
            check(state is not None, "a stand-in after %.0f s: %s" % (time.monotonic() - began, [(r["name"], NAME.get(r["server"])) for r in (state or {"alwaysOn": {"routes": []}})["alwaysOn"]["routes"]]))
            time.sleep(4)
            check(one.longest() < 75, "its site failed for %.0f s" % one.longest())
            check(max(traffic.longest(), two.longest()) < 6, "the rest was interrupted for %.1f s and %.1f s" % (traffic.longest(), two.longest()))
            one.stopped = two.stopped = True
            servers.start("DE-1")
        if "country" in only:
            moves("country: PL-1 dies", ["PL-1"], ["PL-2"])
        if "abroad" in only:
            moves("abroad: all of Poland is dead", ["PL-1", "PL-2"], ["DE-1"] if "pins" not in only else ["DE-1", "FI-1"])  # DE-1 has just let a pinned site down
        if "elsewhere" in only:
            moves("elsewhere: the whole subscription is dead", ["PL-1", "PL-2", "DE-1"], ["FI-1"])
        if "nothing" in only:
            print("nothing: no server is left")
            servers.stop()
            state = app.wait(lambda s: s.get("verdict") == "searching", 60)
            check(state is not None, "V2pn says it searches")
            time.sleep(60)
            state = app.status()
            check(state.get("connected") is True and state.get("verdict") == "searching", "a minute later: on and searching")
            traffic.reset()
            began = time.monotonic()
            servers.start("DE-1")
            state = app.wait(app.working_on("DE-1"), 120)
            check(state is not None, "DE-1 is back: connected in %.0f s" % (time.monotonic() - began))
        for name in ID:
            if name not in servers.running:
                servers.start(name)
        if "core" in only:
            print("core: V2pn's own core is killed")
            time.sleep(5)
            before = app.where()
            traffic.reset()
            pid = app.core_pid()
            subprocess.run(["taskkill", "/F", "/PID", str(pid)], stdout=subprocess.DEVNULL, creationflags=HIDDEN)
            time.sleep(4)
            state = app.wait(app.working_on(before), 60)
            time.sleep(2)
            check(state is not None and app.core_pid() not in (None, pid), "a new core, the same server %s" % app.where())
            check(traffic.longest() < 20, "requests failed for %.0f s" % traffic.longest())
        if "port" in only:
            print("port: another program takes V2pn's port")
            before = app.where()
            subprocess.run(["taskkill", "/F", "/PID", str(app.core_pid())], stdout=subprocess.DEVNULL, creationflags=HIDDEN)
            squatter = None
            for _ in range(200):
                try:
                    squatter = socket.socket()
                    squatter.bind(("127.0.0.1", PORT))
                    squatter.listen(1)
                    break
                except OSError:
                    squatter = None
                    time.sleep(0.005)
            check(squatter is not None, "the port is held by this test")
            time.sleep(75)
            state = app.status()
            check(state.get("connected") is True, "after 75 s V2pn is still on (%s)" % state.get("verdict"))
            check(name_of(state) == before, "and did not hop between servers")
            if squatter:
                squatter.close()
            began = time.monotonic()
            state = app.wait(app.working_on(before), 150)
            check(state is not None, "the port is free: connected in %.0f s" % (time.monotonic() - began))
        if "lists" in only:
            print("lists: the lists the route names are gone")
            app.ctl("route", "ru-direct")
            state = app.wait(lambda s: s.get("route") == "ru-direct" and app.working_on(*ID)(s), 180)
            check(state is not None, "connected with the route ru-direct")
            before = app.where()
            lists = os.path.join(app.dir, "bin", "geosite.dat")
            size = os.path.getsize(lists)
            # One list of one site, "none": a file the core reads and finds nothing in.
            with open(lists, "wb") as f:
                f.write(bytes([0x0A, 0x0F, 0x0A, 0x04]) + b"NONE" + bytes([0x12, 0x07, 0x08, 0x02, 0x12, 0x03]) + b"a.b")
            subprocess.run(["taskkill", "/F", "/PID", str(app.core_pid())], stdout=subprocess.DEVNULL, creationflags=HIDDEN)
            began = time.monotonic()
            time.sleep(5)
            print("       V2pn says: %s, %s" % (app.status().get("verdict"), app.status().get("failureReason")))
            state = app.wait(app.working_on(before), 300)
            check(state is not None and os.path.getsize(lists) > 1000000, "the lists are back (%d of %d bytes), connected to %s in %.0f s"
                  % (os.path.getsize(lists), size, app.where(), time.monotonic() - began))
        if "crash" in only:
            print("crash: V2pn itself is killed")
            before = app.where()
            program = os.path.join(app.dir, "V2pn.exe")
            check(subprocess.run(["schtasks", "/Query", "/TN", TASK], capture_output=True, creationflags=HIDDEN).returncode == 0, "Windows has the task")
            costs = []
            for _ in range(5):
                began = time.monotonic()
                subprocess.run([program, "--revive"], creationflags=HIDDEN)
                costs.append(time.monotonic() - began)
            check(len(app.pids("V2pn.exe")) == 1, "a run of the task beside a running V2pn ends by itself: %s ms" % ", ".join("%.0f" % (c * 1000) for c in costs))
            old = app.pids("V2pn.exe")
            check(len(old) == 1, "one V2pn runs")
            traffic.reset()
            for pid in old:
                subprocess.run(["taskkill", "/F", "/PID", str(pid)], stdout=subprocess.DEVNULL, creationflags=HIDDEN)
            began = time.monotonic()
            # Not with v2pnctl: it starts a V2pn that does not run, and Windows is what is tested here.
            while not app.pids("V2pn.exe") and time.monotonic() - began < 75:
                time.sleep(1)
            print("       V2pn runs again after %.0f s" % (time.monotonic() - began))
            state = app.wait(app.working_on(before), 60)
            new = app.pids("V2pn.exe")
            check(state is not None and len(new) == 1 and new != old, "started again and connected to %s in %.0f s" % (app.where(), time.monotonic() - began))
            time.sleep(2)
            print("       requests failed for %.0f s" % traffic.longest())
            starts = app.starts()
            print("       " + "\n       ".join(starts[-2:]))
            check(len(starts) > 1 and "--revive" in starts[-1] and ("not as administrator" in starts[-1]) == ("not as administrator" in starts[-2]),
                  "Windows started it, with the rights it had")
            # As if the person had closed it: the trail says so.
            for pid in new:
                subprocess.run(["taskkill", "/F", "/PID", str(pid)], stdout=subprocess.DEVNULL, creationflags=HIDDEN)
            trail = os.path.join(app.dir, "guiLogs", "run.txt")
            with open(trail, encoding="utf-8") as f:
                text = f.read()
            with open(trail, "w", encoding="utf-8") as f:
                f.write(text.replace("state=Running", "state=Closed"))
            time.sleep(75)
            check(not app.pids("V2pn.exe"), "a V2pn that was closed stays closed")
            subprocess.run(["schtasks", "/Delete", "/TN", TASK, "/F"], capture_output=True, creationflags=HIDDEN)
            app.sandbox("-Launch")
            check(app.wait(app.working_on(before), 60) is not None, "started by hand: connected to %s" % app.where())
        if "home" in only:
            print("home: Poland answers again")
            if app.where() in ("PL-1", "PL-2"):
                servers.stop("PL-1", "PL-2")
                app.wait(app.working_on("DE-1"), 90)
                servers.start("PL-1")
                servers.start("PL-2")
            traffic.reset()
            began = time.monotonic()
            state = app.wait(app.working_on("PL-1"), 20 * 60)
            time.sleep(2)
            check(state is not None, "back on %s after %.0f min" % (app.where(), (time.monotonic() - began) / 60))
            check(traffic.longest() < 6, "the return cost %.1f s" % traffic.longest())
        print("requests: %d good, %d failed" % (traffic.ok, traffic.bad))
        print(json.dumps(app.status().get("alwaysOn"), ensure_ascii=False))
    finally:
        traffic.stopped = True
        print("--- what V2pn's log says")
        try:
            print("\n".join(line[11:23] + " " + line.split("INFO ", 1)[-1][:220] for line in app.log()))
        except OSError as error:
            print(error)
        if "crash" in only:
            # Before the sandbox is stopped, or Windows brings it back.
            subprocess.run(["schtasks", "/Delete", "/TN", TASK, "/F"], capture_output=True, creationflags=HIDDEN)
        if not args.keep:
            app.sandbox("-Stop")
            servers.stop()
    sys.exit(1 if failed else 0)


if __name__ == "__main__":
    main()
