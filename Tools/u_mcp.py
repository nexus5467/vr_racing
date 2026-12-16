import json, subprocess, sys, threading, queue, time, os

CODEXE = r"C:\Program Files\Tuanjie\Tuanjie AI\Tuanjie Cowork\cli\bin\win32-x64\codely.exe"
PROJ = r"D:\Unity\vr_racing"


class Client:
    def __init__(self, timeout=300, debug=False):
        cmd = [CODEXE, "serve", "unity-mcp", "--stdio", "--unity-project-path", PROJ]
        if debug:
            cmd.append("--debug")
        self.p = subprocess.Popen(cmd, stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                                  stderr=subprocess.PIPE, cwd=PROJ, bufsize=0)
        self.q = queue.Queue()
        self.err = []
        threading.Thread(target=self._reader, daemon=True).start()
        threading.Thread(target=self._errreader, daemon=True).start()
        self._id = 0

    def _errreader(self):
        for line in iter(self.p.stderr.readline, b""):
            self.err.append(line.decode("utf-8", "replace").rstrip())
            if len(self.err) > 400:
                self.err.pop(0)

    def _reader(self):
        buf = b""
        while True:
            ch = self.p.stdout.read(1)
            if not ch:
                break
            buf += ch
            if buf.startswith(b"Content-Length:"):
                if b"\r\n\r\n" in buf:
                    head, rest = buf.split(b"\r\n\r\n", 1)
                    try:
                        n = int(head.split(b":")[1].strip())
                    except Exception:
                        n = 0
                    while len(rest) < n:
                        more = self.p.stdout.read(n - len(rest))
                        if not more:
                            break
                        rest += more
                    if len(rest) >= n:
                        self.q.put(rest[:n].decode("utf-8", "replace"))
                        buf = rest[n:]
            elif buf.endswith(b"\n") and buf.strip().startswith(b"{"):
                self.q.put(buf.decode("utf-8", "replace"))
                buf = b""

    def send(self, obj):
        data = json.dumps(obj).encode()
        self.p.stdin.write(b"Content-Length: %d\r\n\r\n" % len(data) + data)
        self.p.stdin.flush()

    def wait_id(self, want, timeout):
        t0 = time.time()
        while time.time() - t0 < timeout:
            try:
                msg = self.q.get(timeout=0.5)
            except queue.Empty:
                if self.p.poll() is not None:
                    return None
                continue
            try:
                o = json.loads(msg)
            except Exception:
                continue
            if o.get("id") == want:
                return o
        return None

    def rpc(self, method, params, timeout=120):
        self._id += 1
        i = self._id
        self.send({"jsonrpc": "2.0", "id": i, "method": method, "params": params})
        return self.wait_id(i, timeout)

    def call_tool(self, name, args, timeout=300):
        r = self.rpc("tools/call", {"name": name, "arguments": args}, timeout)
        if r is None:
            return None
        res = r.get("result") or r.get("error")
        return res

    def close(self):
        try:
            self.p.kill()
        except Exception:
            pass


def main():
    tool = sys.argv[1]
    args = json.loads(sys.argv[2]) if len(sys.argv) > 2 else {}
    to = int(sys.argv[3]) if len(sys.argv) > 3 else 300
    c = Client()
    init = c.rpc("initialize", {"protocolVersion": "2024-11-05", "capabilities": {},
                                "clientInfo": {"name": "wb", "version": "1.0"}}, timeout=90)
    if init is None:
        print("INIT_FAILED")
        print("\n".join(c.err[-40:]))
        c.close()
        return
    c.send({"jsonrpc": "2.0", "method": "notifications/initialized", "params": {}})
    res = c.call_tool(tool, args, to)
    print(json.dumps(res, ensure_ascii=False, indent=1) if res is not None else "TOOL_NO_RESULT")
    if res is None:
        print("\n".join(c.err[-40:]))
    c.close()


if __name__ == "__main__":
    main()
