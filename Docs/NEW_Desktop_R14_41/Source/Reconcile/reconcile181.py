from pathlib import Path
import csv
here=Path(__file__).resolve().parent
source=here.parents[1]/'World/Assets/NEW_R10/Runtime/R172City.cs'
dest=here.parent/'Assets/NEW_R10/Runtime/R172City.cs'
s=source.read_text('utf-8-sig')
names=sorted({r['old'] for r in csv.DictReader((here/'Conflicts181.csv').open(encoding='utf8')) if r['old']})
assert len(names)==31
s=s.replace('using UnityEngine.Rendering;', 'using UnityEngine.Rendering;\nusing UnityEngine.SceneManagement;')
s=s.replace('        public void Build(Transform root){','''        // R181. Match only the independent legacy shop overlays whose mesh
        // intersects the new bays. Building shells and the road use other roots.
        static readonly string[] obsoleteFascias={
'''+''.join('            "'+n+'",\n' for n in names)+'''        };
        readonly System.Collections.Generic.List<MeshRenderer> oldShops=new System.Collections.Generic.List<MeshRenderer>(31);
        void Reconcile(Scene scene,LoadSceneMode mode){
            if(!scene.isLoaded||scene.name!="RaceTest_NewTrack_2500")return;
            foreach(var root in scene.GetRootGameObjects()){
                if(root.name!="NEW_R05_City")continue;
                int matched=0;
                foreach(string key in obsoleteFascias){
                    var shop=root.transform.Find(key);
                    if(!shop)continue;
                    var front=shop.Find("Near");
                    if(!front||!front.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh||
                       !key.StartsWith(filter.sharedMesh.name+"_",System.StringComparison.Ordinal)||
                       !front.TryGetComponent<MeshRenderer>(out var renderer))continue;
                    matched++;
                    if(!renderer.enabled)continue;
                    oldShops.Add(renderer);
                    renderer.enabled=false;
                }
                Debug.Log($"R181 overlap matched={matched} inactive={oldShops.Count} checked={Shops}");
            }
        }
        public void Build(Transform root){
            if(Shops==216 && Blades==68){
                for(int i=0;i<SceneManager.sceneCount;i++)Reconcile(SceneManager.GetSceneAt(i),LoadSceneMode.Single);
                SceneManager.sceneLoaded+=Reconcile;
            }''')
s=s.replace('        public void Release(){','''        public void Release(){
            SceneManager.sceneLoaded-=Reconcile;
            foreach(var renderer in oldShops)if(renderer)renderer.enabled=true;
            oldShops.Clear();''')
dest.write_bytes(s.encode())
