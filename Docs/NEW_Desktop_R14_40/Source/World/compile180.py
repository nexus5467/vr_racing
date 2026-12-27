"""D3D11 single-eye and stereo stage compilation. Run from Windows with Python."""
import sys,pathlib,subprocess,tempfile
assets=pathlib.Path(sys.argv[1]).resolve()
folder=pathlib.Path(__file__).resolve().parent
world=folder.parent/'Assets'
stage=world if (world/'NEW_R10/Resources/R10Street.shader').is_file() else assets
source=folder/'compile177.py'
run=source.read_text('utf-8-sig')
run=run.replace("shader=root/'Resources'/sys.argv[2]","shader=pl.Path(sys.argv[2])")
run=run.replace('else:p=shader.parent/name','else:p=(stage/"NEW_R10/Resources"/name if name=="R160City.cginc" else shader.parent/name)\n if not p.exists() and not name.startswith("Packages/"):p=assets/"NEW_R10/Resources"/name')
run=run.replace('if normal==1:',"""if shader.name=='R146Facade.shader':
     if st:src+='#define _NORMALMAP 1\\n#define _OCCLUSIONMAP 1\\n#define _METALLICSPECGLOSSMAP 1\\n#define _EMISSION 1\\n#define _MAIN_LIGHT_SHADOWS 1\\n'
    if normal==1:""")
for path in ['NEW_R10/Resources/R10Street.shader','NEW_R10/Resources/R146Facade.shader']:
 print(path,flush=True)
 sys.argv=[str(source),str(assets),str(stage/path if (stage/path).is_file() else assets/path),str(stage/'NEW_R10')]
 exec(compile(run,'compile177','exec'),dict(assets=assets,stage=stage))
