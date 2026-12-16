import sys, json
sys.path.insert(0, 'Tools')
import u_http

script = open(sys.argv[1], encoding='utf-8').read()
summary = sys.argv[2] if len(sys.argv) > 2 else "probe"
tool = sys.argv[3] if len(sys.argv) > 3 else "exec_editor_script"
args = {"script": script, "summary": summary}
if tool == "exec_editor_script":
    args["timeoutSeconds"] = 60
r = u_http.tool(tool, args)
print(u_http.text_of(r))
