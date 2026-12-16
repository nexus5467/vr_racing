import json, sys, urllib.request, uuid

URL = "http://127.0.0.1:8765/mcp"
SESSION = {"id": None}


def post(obj, extra_headers=None):
    data = json.dumps(obj).encode()
    req = urllib.request.Request(URL, data=data, method="POST")
    req.add_header("Content-Type", "application/json")
    req.add_header("Accept", "application/json, text/event-stream")
    if SESSION["id"]:
        req.add_header("mcp-session-id", SESSION["id"])
    for k, v in (extra_headers or {}).items():
        req.add_header(k, v)
    try:
        resp = urllib.request.urlopen(req, timeout=300)
    except urllib.error.HTTPError as e:
        return None, e.read().decode("utf-8", "replace"), dict(e.headers)
    sid = resp.headers.get("mcp-session-id")
    if sid:
        SESSION["id"] = sid
    raw = resp.read().decode("utf-8", "replace")
    return resp.headers.get("Content-Type", ""), raw, dict(resp.headers)


def parse_body(ctype, raw):
    if "text/event-stream" in ctype:
        out = []
        for line in raw.splitlines():
            if line.startswith("data:"):
                payload = line[5:].strip()
                if not payload or payload == "[DONE]":
                    continue
                try:
                    out.append(json.loads(payload))
                except Exception:
                    pass
        return out
    try:
        return [json.loads(raw)]
    except Exception:
        return []


def rpc(method, params, wait_id=None):
    mid = wait_id or str(uuid.uuid4())
    ctype, raw, _ = post({"jsonrpc": "2.0", "id": mid, "method": method, "params": params})
    if ctype is None:
        return {"error_raw": raw}
    for o in parse_body(ctype, raw):
        if o.get("id") == mid:
            return o
    return {"raw": raw}


def ensure_init():
    if SESSION["id"]:
        return True
    r = rpc("initialize", {"protocolVersion": "2025-06-18", "capabilities": {},
                           "clientInfo": {"name": "wb", "version": "1.0"}})
    if "error" in r or "error_raw" in r:
        print("INIT_FAIL", json.dumps(r, ensure_ascii=False)[:1200])
        return False
    post({"jsonrpc": "2.0", "method": "notifications/initialized", "params": {}})
    return True


def tool(name, args, timeout=None):
    ensure_init()
    r = rpc("tools/call", {"name": name, "arguments": args})
    return r


def text_of(r):
    res = r.get("result") or {}
    parts = res.get("content") or []
    txt = "\n".join(p.get("text", "") for p in parts if isinstance(p, dict))
    if not txt:
        txt = json.dumps(r, ensure_ascii=False)
    return txt


if __name__ == "__main__":
    if sys.argv[1] == "__list__":
        ensure_init()
        r = rpc("tools/list", {})
        print(json.dumps(r, ensure_ascii=False)[:4000])
        sys.exit(0)
    name = sys.argv[1]
    args = json.loads(sys.argv[2]) if len(sys.argv) > 2 else {}
    print(text_of(tool(name, args)))
