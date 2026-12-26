using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace VRRacing.Desktop
{
    // Dimensions in metres in each closed chassis' coordinate system (+Z forward).
    // Only the selected display car is rigged. Race meshes, physics and materials are untouched.
    public sealed class R148Door : MonoBehaviour
    {
        struct Profile {
            public float side,x,inner,front,rear,sill,rail,roof,rake,angle;
            public Profile(float width,float cut,float hinge,float latch,float lower,float belt,float upper,float slope,float turn=63){
                side=width<0?-1:1;x=Mathf.Abs(width);inner=cut;front=hinge;rear=latch;
                sill=lower;rail=belt;roof=upper;rake=slope;angle=turn;
            }
        }
        static readonly Profile[] sizes={
            new Profile(-.942f,.676f,.304f,-1.01f,.223f,.844f,1.05f,.067f),
            new Profile(-.894f,.651f,.546f,-.824f,.227f,.94f,1.274f,.412f),
            new Profile(-.897f,.643f,.668f,-.616f,.201f,.935f,1.316f,.539f),
            new Profile(-.896f,.625f,.653f,-.695f,.242f,.775f,1.025f,.482f,57),
            new Profile(-.785f,.581f,.504f,-.73f,.233f,.884f,1.358f,.372f),
            new Profile(-.865f,.635f,.56f,-.742f,.202f,.926f,1.372f,.434f),
            new Profile(-.856f,.641f,.419f,-.848f,.205f,.872f,1.151f,.407f),
            new Profile(-.894f,.623f,.655f,-.695f,.246f,.78f,1.023f,.49f,56),
            new Profile(-.871f,.64f,.417f,-.843f,.209f,.865f,1.151f,.407f),
            new Profile(.788f,.604f,.743f,-.585f,.29f,.86f,1.308f,.40f),
            new Profile(.804f,.647f,.766f,-.573f,.293f,.886f,1.262f,.4f),
            new Profile(-.833f,.57f,.767f,-.242f,.419f,1.084f,1.544f,.3f,59)
        };
        // Lower window opening measured independently of the padded door rail.
        // rear glass edge, A-pillar base, lower glass height and roof junction
        static readonly Vector4[] windows={
            new Vector4(-1.01f,.304f,.844f,-1),new Vector4(-.665f,.334f,1.003f,1.274f),
            new Vector4(-.117f,.614f,.973f,1.277f),new Vector4(-.377f,.649f,.841f,1.034f),
            new Vector4(-.385f,.64f,.954f,1.364f),new Vector4(-.229f,.615f,.957f,1.334f),
            new Vector4(-.651f,.454f,.906f,1.174f),new Vector4(-.377f,.649f,.841f,1.034f),
            new Vector4(-.651f,.454f,.906f,1.174f)
        };
        int model;
        public float Angle {get;private set;}
        public float Side=>shape.side;
        public Transform Hinge {get;private set;}
        public Vector3 Handle=>Hinge.TransformPoint(handle);
        public Vector3 Seat {get;private set;}
        public Vector3 Threshold=>chassis.TransformPoint(new Vector3(shape.side*(shape.x+.18f),shape.roof-.27f,shape.rear+.42f));
        public Vector3 Waiting=>chassis.TransformPoint(new Vector3(shape.side*(shape.x+.99f),1.48f,shape.rear-.49f));
        public Vector3 Facing=>chassis.forward;
        public Vector3 InsideLook=>chassis.TransformDirection(new Vector3(shape.side*.12f,-.075f,1));
        Transform chassis;
        Profile shape;
        Vector3 handle;
        readonly List<Object> owned=new List<Object>();
        Material trim,satin,hide,warm;
        int split,native;
        readonly List<GameObject> stationary=new List<GameObject>();
        readonly Dictionary<Renderer,MaterialPropertyBlock> saved=new Dictionary<Renderer,MaterialPropertyBlock>();
        readonly List<(Transform part,Transform parent,int sibling,Vector3 pos,Quaternion rot,Vector3 scale)> mounts=
            new List<(Transform,Transform,int,Vector3,Quaternion,Vector3)>();
        void Hang(Transform part){
            mounts.Add((part,part.parent,part.GetSiblingIndex(),part.localPosition,part.localRotation,part.localScale));
            part.SetParent(Hinge,true);
        }
        Material Finish(Color c,float coat,float metal){
            var m=new Material(Resources.Load<Shader>("R147Finish"));
            m.SetColor("_Tint",c);m.SetVector("_Pack",new Vector4(coat,metal,0,0));owned.Add(m);return m;
        }
        static MeshRenderer Piece(Transform parent,Mesh mesh,Material[] mats,string label){
            var node=new GameObject(label);node.transform.SetParent(parent,false);
            node.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=node.AddComponent<MeshRenderer>();r.sharedMaterials=mats;
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return r;
        }
        void Divide(MeshRenderer source){
            var mesh=source.GetComponent<MeshFilter>().sharedMesh;
            var p=new MaterialPropertyBlock();
            source.GetPropertyBlock(p);saved.Add(source,p.isEmpty?null:p);
            p=new MaterialPropertyBlock();
            p.SetMatrix("_R148Local",chassis.worldToLocalMatrix*source.localToWorldMatrix);
            p.SetVector("_R148Gate",new Vector4(shape.inner,shape.sill,shape.rail,shape.roof));
            p.SetVector("_R148Edge",new Vector4(shape.front,shape.rear,shape.rake,shape.side));
            p.SetVector("_R148Window",windows[model]);
            bool speaker=model==0&&source.name=="Fascia_Speakers";
            float mode=speaker?2f:1f;
            p.SetFloat("_R148Piece",-mode);source.SetPropertyBlock(p);
            var partner=Piece(Hinge,mesh,source.sharedMaterials,"Hinged "+source.name);
            partner.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
            if(speaker)partner.transform.localPosition+=Vector3.left*.046f;
            var a=source.transform.lossyScale;var b=Hinge.lossyScale;
            partner.transform.localScale=new Vector3(a.x/b.x,a.y/b.y,a.z/b.z);
            p.SetFloat("_R148Piece",mode);partner.SetPropertyBlock(p);
            split++;
        }
        public void Rig(R147Catalogue.Entry exhibit,int id){
            model=id;shape=sizes[id];chassis=exhibit.root.GetChild(0);
            Seat=exhibit.root.TransformPoint(exhibit.seat);
            Hinge=new GameObject("Driver hinge").transform;Hinge.SetParent(chassis,false);
            Hinge.localPosition=new Vector3(shape.side*(shape.x-.05f),0,shape.front);
            bool hasCard=false;
            var all=chassis.GetComponentsInChildren<MeshRenderer>();
            foreach(var r in all){
                var n=r.name;
                if(n=="R150 door trim"||n=="R151 driver mirror"){
                    Hang(r.transform);
                    if(n=="R151 driver mirror")continue;
                    if(id==0)r.transform.localPosition+=Vector3.left*.062f;
                    hasCard=true;
                    continue;
                }
                if(id>=9){
                    bool driver=id==11?(n=="GMS_4x4_Door_Left"||n=="GMS_4x4_Body_Glass_Left"):n.Contains("Door_F_R");
                    if(driver&&!r.transform.IsChildOf(Hinge)){
                        Hang(r.transform);native++;
                    }
                }else if(id==0){
                    // The complete seat (out to x=-.762), dashboard and A-pillar
                    // capping belong to the chassis. Neither the interior nor its
                    // piping contains a moving door trim component.
                    if(n=="body_car"||n=="Fascia_Speakers"||n=="Door_Controls"||n=="Exhibit 0")Divide(r);
                }else if(n=="Body"||n=="Near")Divide(r);
            }
            trim=Finish(new Color(.012f,.015f,.019f),.08f,.02f);
            satin=Finish(new Color(.255f,.28f,.32f),.61f,.64f);
            hide=Finish(id==1?new Color(.165f,.068f,.029f):new Color(.039f,.046f,.056f),.12f,.03f);
            warm=Finish(new Color(.68f,.072f,.02f),.61f,.13f);
            float height=shape.rail-shape.sill;
            float length=shape.front-shape.rear;
            float rear=shape.rear+.065f;
            float mid=(shape.front+rear)*.5f;
            float x=shape.x;
            float bottom=shape.sill;
            // The padded lower return, pull recess and bevels rotate with the metal.
            float backing=id==0?.828f:shape.inner+.069f;
            Bead(Hinge,backing,bottom+height*.47f,mid+.025f,.13f,height*.84f,length-.247f,.071f,hide);
            if(!hasCard){
                Bead(Hinge,shape.inner+.001f,bottom+.57f*height,mid,.034f,.095f,length*.562f,.029f,trim);
                Bead(Hinge,shape.inner-.016f,bottom+.59f*height,mid,.027f,.033f,length*.423f,.012f,satin);
                Bead(Hinge,shape.inner+.005f,bottom+.815f*height,mid,.023f,.009f,length*.64f,.004f,satin);
            }
            Bead(Hinge,x-.109f,bottom+.22f*height,rear+.093f,.062f,.039f,.112f,.014f,warm);
            if(split>0){
                Bead(Hinge,(x+shape.inner)*.5f,bottom+height*.64f,rear-.005f,x-shape.inner-.047f,height*.53f,.049f,.019f,trim);
                Bead(Hinge,(x+shape.inner)*.5f,bottom+.054f,mid+.054f,x-shape.inner-.041f,.087f,length-.35f,.03f,trim);
                Bead(chassis,(x+shape.inner)*.5f,bottom-.039f,mid,x-shape.inner-.041f,.069f,length-.03f,.022f,trim);
                Bead(chassis,shape.inner+.073f,bottom-.004f,mid,.079f,.014f,length*.59f,.006f,satin);
                // Cap both sides of the opening. These strips share the trim
                // batches and follow the same rocker kick and belt as R148Clip.
                Return(chassis,true);Return(chassis,false);
                Return(Hinge,true);Return(Hinge,false);
                if(id==0){
                    // A-pillar foot, instrument end plate, upper door roll and
                    // the two hinge knuckles visible from beside the driver.
                    Bead(chassis,.731f,.566f,.221f,.092f,.595f,.229f,.079f,trim);
                    Bead(chassis,.722f,.706f,.150f,.045f,.282f,.176f,.078f,hide);
                    Bead(chassis,.718f,.753f,.158f,.017f,.136f,.085f,.037f,trim);
                    Bead(Hinge,.821f,.795f,-.345f,.124f,.112f,1.135f,.045f,trim);
                    Bead(Hinge,.779f,.821f,-.349f,.043f,.036f,1.051f,.017f,hide);
                    for(int j=0;j<2;j++){
                        float level=.409f+j*.258f;
                        Bead(chassis,.842f,level,.314f,.115f,.068f,.069f,.020f,hide);
                        Bead(Hinge,.862f,level,.259f,.085f,.042f,.087f,.015f,trim);
                        Bead(chassis,.891f,level,.302f,.023f,.078f,.025f,.012f,satin);
                    }
                }
            }
            // Carpet and stitched sill remain in the display car after the door rotates.
            float floor=bottom+.031f;
            // Keep the fascia vents on the fixed dash and carry the carpet
            // past the pedal box so the light platform cannot show through.
            Bead(chassis,.365f,floor-.031f,mid+.14f,.715f,.051f,length+.42f,.019f,trim);
            Bead(chassis,.37f,floor+.14f,shape.front+.21f,.694f,.348f,.063f,.025f,trim);
            Bead(chassis,.38f,floor,mid,.602f,.033f,length+.11f,.014f,trim);
            Bead(chassis,.398f,floor+.022f,mid+.152f,.467f,.016f,length*.56f,.007f,hide);
            for(int i=0;i<6;i++)
                Bead(chassis,.27f+i*.05f,floor+.031f,mid+.188f,.012f,.006f,.36f,.002f,trim);
            Bead(chassis,shape.inner-.027f,bottom+.031f,mid,.05f,.039f,length*.78f,.016f,hide);
            float y=bottom+height*.79f;
            handle=new Vector3(shape.side*(x+.025f),y,rear+.184f)-Hinge.localPosition;
            if(split>0){
                Bead(Hinge,x-.011f,y,rear+.184f,.067f,.044f,.197f,.019f,trim);
                Bead(Hinge,x+.023f,y+.008f,rear+.184f,.025f,.023f,.161f,.010f,satin);
            }
            // Two rubber seals and a brushed insert, set above the carpet return.
            float plate=length*.51f;
            float lip=shape.inner+.044f;
            Bead(chassis,lip,bottom+.044f,mid,.068f,.013f,plate,.005f,satin);
            for(int j=-1;j<=1;j+=2)
                Bead(chassis,lip+j*.041f,bottom+.041f,mid,.012f,.017f,plate+.096f,.005f,trim);
            for(int j=0;j<3;j++)
                Bead(chassis,lip,bottom+.051f,mid-plate*.36f+.018f*j,.049f,.003f,.009f,.001f,trim);
            // Return flange, latch and inset weatherstrip on the hinged armrest.
            float end=rear+.015f;
            Bead(Hinge,shape.inner+.079f,bottom+height*.52f,end,.098f,height*.68f,.035f,.016f,trim);
            Bead(Hinge,shape.inner+.077f,bottom+height*.62f,end-.019f,.051f,.073f,.008f,.003f,satin);
            Bead(Hinge,shape.inner+.068f,bottom+height*.62f,end-.024f,.039f,.024f,.009f,.004f,trim);
            FlushTrim();
            Debug.Log($"R148 rig id={id} side={shape.side} split={split} native={native}");
        }
        // Keep the stationary floor and moving trim separate. One draw per finish
        // on each side of the hinge, independent of the number of small inserts.
        sealed class Batch {
            public readonly List<Vector3> v=new List<Vector3>();
            public readonly List<int> tri=new List<int>();
        }
        readonly Dictionary<(Transform,Material),Batch> batches=new Dictionary<(Transform,Material),Batch>();
        // Closed jamb with rounded corners, lofted in chassis coordinates.
        // Positive Z is forward, so the stationary and moving folds face
        // opposite directions at the latch and the hinge.
        void Return(Transform parent,bool front){
            var key=(parent,trim);
            if(!batches.TryGetValue(key,out var batch))batches[key]=batch=new Batch();
            var v=batch.v;var t=batch.tri;
            bool moving=parent==Hinge;
            var offset=moving?Hinge.localPosition:Vector3.zero;
            var glass=windows[model];
            float top=model==0?(front?.864f:.904f):glass.z-.052f;
            float dir=front!=moving?1:-1;
            int first=v.Count;
            const int rows=32,sides=12;
            for(int i=0;i<=rows;i++){
                float y=Mathf.Lerp(shape.sill,top,i/(float)rows);
                float low=y-shape.sill;
                float h=Mathf.Clamp01((y-shape.rail)/(shape.roof-shape.rail));
                float edge=front?shape.front-.075f*Mathf.Clamp01(1-low*5)-h*shape.rake:
                    shape.rear+.17f*Mathf.Clamp01(1-low*2.25f)+.048f*h;
                float belt=Mathf.SmoothStep(0,1,Mathf.InverseLerp(glass.z-.205f,glass.z-.012f,y));
                if(model==0){
                    if(front)edge=Mathf.Min(edge,.291f);
                }else if(front)edge=Mathf.Lerp(edge,glass.y+.006f,belt);
                else edge=Mathf.Max(edge,Mathf.Lerp(shape.rear,glass.x-.012f,belt));
                float inner=model==0?(moving?.759f:.693f):shape.inner-.007f;
                float outer=shape.x-.017f-.046f*Mathf.Clamp01(1-low*5);
                outer-=model==0?(front?.062f:.043f)*Mathf.Clamp01((y-.782f)*10):.089f*belt;
                // The two low coupes have a deeply recessed waist below
                // the quarter glass. Stay inside the painted skin there.
                if(model==3||model==7)outer-=front?.053f:.075f;
                else if(model!=0)outer-=.024f;
                float half=Mathf.Max(.023f,(outer-inner)*.5f);
                float depth=moving?.044f:.037f;
                int row=v.Count;
                for(int j=0;j<sides;j++){
                    float a=j*Mathf.PI*2/sides;
                    float x=Mathf.Cos(a),z=Mathf.Sin(a);
                    // Superellipse keeps the visible face broad and the edges soft.
                    x=Mathf.Sign(x)*Mathf.Sqrt(Mathf.Abs(x));
                    z=Mathf.Sign(z)*Mathf.Sqrt(Mathf.Abs(z));
                    v.Add(new Vector3(Side*(inner+half)+x*half,y,edge+dir*(depth+.001f)+z*depth)-offset);
                    if(i==0)continue;
                    int m=row+j,n=row+(j+1)%sides;
                    t.Add(m-sides);t.Add(m);t.Add(n-sides);
                    t.Add(m);t.Add(n);t.Add(n-sides);
                }
            }
            int last=first+rows*sides;
            for(int i=1;i<sides-1;i++){
                t.Add(first);t.Add(first+i);t.Add(first+i+1);
                t.Add(last);t.Add(last+i+1);t.Add(last+i);
            }
        }
        void FlushTrim(){
            foreach(var pair in batches){
                var mesh=new Mesh{name="R150 stitched return"};
                mesh.SetVertices(pair.Value.v);mesh.SetTriangles(pair.Value.tri,0);
                mesh.RecalculateNormals();mesh.UploadMeshData(true);owned.Add(mesh);
                var parent=pair.Key.Item1;
                var piece=Piece(parent,mesh,new[]{pair.Key.Item2},"Cabin trim");
                if(parent==chassis)stationary.Add(piece.gameObject);
            }
            batches.Clear();
        }
        // Rounded extruded upholstery trim, with a three-ring rolled edge.
        void Bead(Transform parent,float x,float y,float z,float depth,float height,float width,float radius,Material material){
            var centre=new Vector3(x*Side,y,z)-(parent==Hinge?Hinge.localPosition:Vector3.zero);
            var key=(parent,material);
            if(!batches.TryGetValue(key,out var batch))batches[key]=batch=new Batch();
            var v=batch.v;var tri=batch.tri;int start=v.Count;
            radius=Mathf.Min(radius,Mathf.Min(height,width)*.499f);
            float bevel=Mathf.Min(depth*.36f,radius*.69f);
            for(int axis=0;axis<4;axis++){
                float dx=axis==0?-depth*.5f:axis==1?-depth*.5f+bevel:axis==2?depth*.5f-bevel:depth*.5f;
                float r=radius-(axis==0||axis==3?bevel:0);
                for(int corner=0;corner<4;corner++)for(int j=0;j<5;j++){
                    float angle=(corner+j/4f)*Mathf.PI*.5f;
                    v.Add(centre+new Vector3(dx,(corner==0||corner==3?1:-1)*(height*.5f-radius)+Mathf.Cos(angle)*r,
                        (corner<2?1:-1)*(width*.5f-radius)+Mathf.Sin(angle)*r));
                }
            }
            for(int j=0;j<20;j++){
                int a=start+j,k=start+(j+1)%20;
                for(int t=0;t<60;t+=20){
                    tri.Add(a+t);tri.Add(k+t);tri.Add(k+t+20);
                    tri.Add(a+t);tri.Add(k+t+20);tri.Add(a+t+20);
                }
                if(j>0&&j<19){
                    tri.Add(start);tri.Add(k);tri.Add(a);
                    tri.Add(start+60);tri.Add(a+60);tri.Add(k+60);
                }
            }
        }
        public void Open(float fraction){
            Angle=Mathf.Clamp01(fraction)*shape.angle;
            Hinge.localRotation=Quaternion.Euler(0,-shape.side*Angle,0);
            R151Contact.Door(model,Hinge,shape.front-shape.rear,Angle);
        }
        // Cancelled inspections must not leave twelve doubled shells in the hall.
        public void RestoreExhibit(){
            Open(0);
            // Restore in reverse mount order, including sibling order and
            // exact local values. Repeated visits must not accumulate drift.
            for(int i=mounts.Count-1;i>=0;i--){
                var m=mounts[i];
                if(!m.part)continue;
                m.part.SetParent(m.parent,false);
                m.part.localPosition=m.pos;m.part.localRotation=m.rot;m.part.localScale=m.scale;
                m.part.SetSiblingIndex(m.sibling);
            }
            foreach(var pair in saved)if(pair.Key)pair.Key.SetPropertyBlock(pair.Value);
            foreach(var part in stationary)if(part)Destroy(part);
            if(Hinge)Destroy(Hinge.gameObject);
            Destroy(this);
        }
        void OnDestroy(){foreach(var obj in owned)if(obj)Destroy(obj);}
    }
}
