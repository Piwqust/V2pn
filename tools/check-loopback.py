"""Offline functional smoke test for the three official Windows x64 package cores.

A synthetic origin, fresh local ports and two ephemeral listeners per core. All
requests are constructed with numeric loopback endpoints. No V2pn launch, OS
proxy, TUN, subscriptions, DNS or public connectivity checks.
"""
import argparse
import base64
import hashlib
import http.client
import http.server
import json
import os
from pathlib import Path
import secrets
import shutil
import socket
import struct
import subprocess
import tempfile
import threading
import time
import zipfile

HOST = "127.0.0.1"
USER = "001"
PASSWORD = "test: # " + secrets.token_hex(8)
PAYLOAD = secrets.token_bytes(128 * 1024)
BINARIES = {
    "xray": "xray/xray.exe", "sing-box": "sing_box/sing-box.exe", "mihomo": "mihomo/mihomo.exe"
}


class Fixture(http.server.BaseHTTPRequestHandler):
    def log_message(self, *args):
        pass

    def do_GET(self):
        if self.path != "/test":
            self.send_error(404)
            return
        self.send_response(200)
        self.send_header("Content-Length", str(len(PAYLOAD)))
        self.send_header("Connection", "close")
        self.end_headers()
        self.wfile.write(PAYLOAD)


def require(ok, message):
    if not ok:
        raise RuntimeError(message)


def reserve():
    sock = socket.socket()
    sock.bind((HOST, 0))
    require(sock.getsockname()[1] != 10808, "Excluded port")
    return sock


def config(name, local, protected):
    accounts = [{"username": USER, "password": PASSWORD}]
    if name == "xray":
        return {"inbounds": [
            {"tag": "local", "listen": HOST, "port": local, "protocol": "mixed", "settings": {"auth": "noauth"}},
            {"tag": "lan", "listen": HOST, "port": protected, "protocol": "mixed",
             "settings": {"auth": "password", "accounts": [{"user": USER, "pass": PASSWORD}]}}],
            "outbounds": [{"protocol": "freedom"}]}
    if name == "sing-box":
        return {"inbounds": [
            {"tag": "local", "listen": HOST, "listen_port": local, "type": "mixed"},
            {"tag": "lan", "listen": HOST, "listen_port": protected, "type": "mixed", "users": accounts}],
            "outbounds": [{"type": "direct"}]}
    return {"mixed-port": local, "allow-lan": False, "bind-address": HOST,
            "listeners": [{"name": "v2pn-lan", "type": "mixed", "listen": HOST,
                           "port": protected, "users": accounts, "udp": False}],
            "mode": "rule", "rules": ["MATCH,DIRECT"], "dns": {"enable": False}}


def exact(sock, count):
    data = b""
    while len(data) < count:
        part = sock.recv(count - len(data))
        require(part, "Truncated SOCKS reply")
        data += part
    return data


def transfer(port, origin, socks, login, allow, payload=PAYLOAD, connect_timeout=5):
    with socket.create_connection((HOST, port), timeout=connect_timeout) as conn:
        conn.settimeout(5)
        if socks:
            conn.sendall(b"\x05\x01" + (b"\x02" if login else b"\x00"))
            try:
                reply = exact(conn, 2)
            except (ConnectionResetError, RuntimeError):
                if not allow and not login:
                    return
                raise
            if not allow and not login:
                # Mihomo challenges with username/password even if only no-auth was offered.
                require(reply in (b"\x05\xff", b"\x05\x02"), f"Anonymous method: {reply.hex()}")
                return
            require(reply == (b"\x05\x02" if login else b"\x05\x00"), "Unexpected SOCKS5 method")
            if login:
                password = PASSWORD if allow else "invalid"
                conn.sendall(b"\x01" + bytes([len(USER)]) + USER.encode() +
                             bytes([len(password)]) + password.encode())
                result = exact(conn, 2)
                if not allow:
                    require(result[0] == 1 and result[1] != 0, "Invalid password accepted")
                    return
                require(result == b"\x01\x00", "SOCKS5 auth failed")
            conn.sendall(b"\x05\x01\x00\x01" + socket.inet_aton(HOST) + struct.pack("!H", origin))
            head = exact(conn, 4)
            require(head[:2] == b"\x05\x00", "SOCKS5 CONNECT failed")
            exact(conn, (exact(conn, 1)[0] if head[3] == 3 else {1: 4, 4: 16}[head[3]]) + 2)
        url = "/test" if socks else f"http://{HOST}:{origin}/test"
        auth = ""
        if login and not socks:
            password = PASSWORD if allow else "invalid"
            token = base64.b64encode(f"{USER}:{password}".encode()).decode()
            auth = f"Proxy-Authorization: Basic {token}\r\n"
        conn.sendall(f"GET {url} HTTP/1.1\r\nHost: {HOST}:{origin}\r\n{auth}Connection: close\r\n\r\n".encode())
        response = http.client.HTTPResponse(conn)
        response.begin()
        if not allow:
            require(response.status in (403, 407), f"Expected HTTP refusal, got {response.status}")
            return
        require(response.status == 200 and response.read() == payload, "Payload mismatch or origin unavailable")


class Upstream(http.server.BaseHTTPRequestHandler):
    """Two deliberately different responses. Never forward a request or open another socket."""
    def log_message(self, *args):
        pass

    def do_CONNECT(self):
        require(self.path == self.server.target, "Unexpected CONNECT destination")
        self.send_response_only(200)
        self.end_headers()
        self.close_connection = False

    def do_GET(self):
        require(self.path in ("/test", f"http://{self.server.target}/test"), "Unexpected path")
        self.send_response(200)
        self.send_header("Content-Length", str(len(self.server.payload)))
        self.end_headers()
        self.wfile.write(self.server.payload)


def use_upstream(data, name, port):
    if name == "xray":
        data["outbounds"] = [{"protocol": "http", "settings": {"address": HOST, "port": port}}]
    elif name == "sing-box":
        data["outbounds"] = [{"type": "http", "server": HOST, "server_port": port}]
    else:
        data["proxies"] = [{"name": "test", "type": "http", "server": HOST, "port": port}]
        data["rules"] = ["MATCH,test"]


def measure_switches(name, folder, origin, rounds):
    # Reuse the same isolated listener. A stale connection cannot pass the next payload check.
    with http.server.ThreadingHTTPServer((HOST, 0), Upstream) as a, \
            http.server.ThreadingHTTPServer((HOST, 0), Upstream) as b:
        for server in (a, b):
            server.target = f"{HOST}:{origin}"
            server.payload = secrets.token_bytes(2048)
            threading.Thread(target=server.serve_forever, daemon=True).start()
        try:
            with reserve() as x, reserve() as y:
                ports = (x.getsockname()[1], y.getsockname()[1])
            timings = []
            start = time.perf_counter()
            for i in range(rounds + 1):
                server = (a, b)[i % 2]
                stamp = run(name, folder, origin, server, ports)
                timings.append(round((stamp - start) * 1000, 1))
                start = stamp  # Includes stopping the previous child and verifying the next reply.
            print(name, "cold_ms", timings[0], "switch_ms", timings[1:], flush=True)
        finally:
            a.shutdown()
            b.shutdown()


def run(name, folder, origin, upstream=None, ports=None):
    exe = folder / BINARIES[name]
    path = folder / ("config.yaml" if name == "mihomo" else "config.json")
    if ports is None:
        with reserve() as a, reserve() as b:
            ports = (a.getsockname()[1], b.getsockname()[1])
    local, protected = ports
    data = config(name, local, protected)
    if upstream is not None:
        use_upstream(data, name, upstream.server_port)
    path.write_text(json.dumps(data), encoding="utf-8")
    args = (["-d", str(folder), "-f", str(path)] if name == "mihomo" else ["run", "-c", str(path)])
    env = {k: v for k, v in os.environ.items() if not k.lower().endswith("_proxy") and
           not k.lower().startswith(("xray.", "xray_", "sing_box_", "mihomo_"))}
    with (folder / "test.log").open("wb") as log:
        proc = subprocess.Popen([str(exe), *args], cwd=folder, stdout=log, stderr=log,
                                creationflags=subprocess.CREATE_NO_WINDOW, env=env)
        try:
            end = time.monotonic() + 15
            while True:
                if proc.poll() is not None:
                    detail = (folder / "test.log").read_text(encoding="utf-8", errors="replace")[-600:]
                    raise RuntimeError(f"{name} exited with {proc.returncode}: {detail}")
                try:
                    if upstream is not None:
                        transfer(local, origin, True, False, True, upstream.payload, connect_timeout=.02)
                        return time.perf_counter()
                    with socket.create_connection((HOST, local), timeout=.25):
                        break
                except OSError:
                    require(time.monotonic() < end, f"{name} startup timeout")
                    time.sleep(.01 if upstream is not None else .08)
            for protocol in (False, True):
                for label, port, auth, allow in (("local",local,False,True),
                        ("anonymous refusal",protected,False,False),("invalid password",protected,True,False),
                        ("authenticated",protected,True,True)):
                    transfer(port, origin, protocol, auth, allow)
                    print(name, "SOCKS5" if protocol else "HTTP", label, "PASS", flush=True)
        finally:
            if proc.poll() is None:
                proc.terminate()
                proc.wait(timeout=10)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    parser.add_argument("--sha256", required=True, help="Expected digest of your trusted local release ZIP")
    parser.add_argument("--switches", type=int, default=0, choices=range(0, 21), metavar="N",
                        help="Measure N restarts between two loopback-only HTTP upstreams (0-20)")
    args = parser.parse_args()
    require(os.name == "nt", "Windows x64 only")
    with args.archive.open("rb") as file, tempfile.TemporaryDirectory(prefix="v2pn-core-smoke-") as root:
        require(hashlib.file_digest(file,"sha256").hexdigest() == args.sha256.lower(), "Archive hash mismatch")
        with zipfile.ZipFile(file) as package, http.server.ThreadingHTTPServer((HOST,0),Fixture) as server:
            threading.Thread(target=server.serve_forever, daemon=True).start()
            try:
                test_cores(package, server, root, args.switches)
            finally:
                server.shutdown()
    print(f"{8 * len(BINARIES)} local protocol checks passed. Temporary processes stopped.")


def test_cores(package, server, root, switches=0):
    for name in BINARIES:
        folder = Path(root) / name
        files = [BINARIES[name]]
        if name == "sing-box":
            files.append("sing_box/libcronet.dll")
        if name == "mihomo":
            files.extend(["Country.mmdb", "geoip.dat", "geosite.dat", "geoip.metadb"])
        for rel in files:
            dest = folder / rel
            dest.parent.mkdir(parents=True,exist_ok=True)
            with package.open("V2pn/bin/" + rel) as source, dest.open("xb") as target:
                shutil.copyfileobj(source, target)
        run(name, folder, server.server_port)
        if switches:
            measure_switches(name, folder, server.server_port, switches)


if __name__ == "__main__":
    main()
