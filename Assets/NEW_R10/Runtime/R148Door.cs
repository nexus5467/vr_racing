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
        readonly Dictionary<Transform,Transform> parents=new Dictionary<Transform,Transform>();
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
            p.SetFloat("_R148Piece",-1);source.SetPropertyBlock(p);
            var partner=Piece(Hinge,mesh,source.sharedMaterials,"Hinged "+source.name);
            partner.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
            var a=source.transform.lossyScale;var b=Hinge.lossyScale;
            partner.transform.localScale=new Vector3(a.x/b.x,a.y/b.y,a.z/b.z);
            p.SetFloat("_R148Piece",1);partner.SetPropertyBlock(p);
            split++;
        }
        public void Rig(R147Catalogue.Entry exhibit,int id){
            model=id;shape=sizes[id];chassis=exhibit.root.GetChild(0);
            Seat=exhibit.root.TransformPoint(exhibit.seat);
            Hinge=new GameObject("Driver hinge").transform;Hinge.SetParent(chassis,false);
            Hinge.localPosition=new Vector3(shape.side*(shape.x-.05f),0,shape.front);
            var all=chassis.GetComponentsInChildren<MeshRenderer>();
            foreach(var r in all){
                var n=r.name;
                if(id>=9){
                    bool driver=id==11?(n=="GMS_4x4_Door_Left"||n=="GMS_4x4_Body_Glass_Left"):n.Contains("Door_F_R");
                    if(driver&&!r.transform.IsChildOf(Hinge)){
                        parents.Add(r.transform,r.transform.parent);
                        r.transform.SetParent(Hinge,true);native++;
                    }
                }else if(id==0){
                    if(n=="body_car"||n=="interior_car"||n=="Door_Controls"||n=="Cabin_Piping"||
                       n=="Exhibit 0"||n=="Exhibit 4")Divide(r);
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
            Bead(Hinge,shape.inner+.069f,bottom+height*.47f,mid+.025f,.13f,height*.84f,length-.247f,.071f,hide);
            Bead(Hinge,shape.inner+.001f,bottom+.57f*height,mid,.034f,.095f,length*.562f,.029f,trim);
            Bead(Hinge,shape.inner-.016f,bottom+.59f*height,mid,.027f,.033f,length*.423f,.012f,satin);
            Bead(Hinge,shape.inner+.005f,bottom+.815f*height,mid,.023f,.009f,length*.64f,.004f,satin);
            Bead(Hinge,x-.109f,bottom+.22f*height,rear+.093f,.062f,.039f,.112f,.014f,warm);
            if(split>0){
                Bead(Hinge,(x+shape.inner)*.5f,bottom+height*.64f,rear-.005f,x-shape.inner-.047f,height*.53f,.049f,.019f,trim);
                Bead(Hinge,(x+shape.inner)*.5f,bottom+.054f,mid+.054f,x-shape.inner-.041f,.087f,length-.35f,.03f,trim);
                Bead(chassis,(x+shape.inner)*.5f,bottom-.039f,mid,x-shape.inner-.041f,.069f,length-.03f,.022f,trim);
                Bead(chassis,shape.inner+.073f,bottom-.004f,mid,.079f,.014f,length*.59f,.006f,satin);
                Bead(chassis,shape.inner+.035f,bottom+height*.49f,shape.rear-.021f,.11f,height,.095f,.041f,trim);
                Bead(chassis,shape.inner+.062f,bottom+height*.55f,shape.front+.011f,.12f,height*1.11f,.105f,.037f,trim);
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
            Debug.Log($"R148 rig id={id} side={shape.side} split={split} native={native}");
        }
        // Rounded extruded upholstery trim, with a three-ring rolled edge.
        void Bead(Transform parent,float x,float y,float z,float depth,float height,float width,float radius,Material material){
            var centre=new Vector3(x*Side,y,z)-(parent==Hinge?Hinge.localPosition:Vector3.zero);
            var v=new List<Vector3>();var tri=new List<int>();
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
                int k=(j+1)%20;
                for(int t=0;t<60;t+=20){
                    tri.AddRange(new[]{j+t,k+t,k+t+20,j+t,k+t+20,j+t+20});
                }
                if(j>0&&j<19)tri.AddRange(new[]{0,k,j,60,60+j,60+k});
            }
            var geo=new Mesh{name="R148 trim",vertices=v.ToArray(),triangles=tri.ToArray()};
            geo.RecalculateNormals();geo.UploadMeshData(true);owned.Add(geo);
            var piece=Piece(parent,geo,new[]{material},"Cabin trim");
            if(parent==chassis)stationary.Add(piece.gameObject);
        }
        public void Open(float fraction){
            Angle=Mathf.Clamp01(fraction)*shape.angle;
            Hinge.localRotation=Quaternion.Euler(0,-shape.side*Angle,0);
        }
        // Cancelled inspections must not leave twelve doubled shells in the hall.
        public void RestoreExhibit(){
            Open(0);
            foreach(var pair in parents)if(pair.Key)pair.Key.SetParent(pair.Value,true);
            foreach(var pair in saved)if(pair.Key)pair.Key.SetPropertyBlock(pair.Value);
            foreach(var part in stationary)if(part)Destroy(part);
            if(Hinge)Destroy(Hinge.gameObject);
            Destroy(this);
        }
        void OnDestroy(){foreach(var obj in owned)if(obj)Destroy(obj);}
    }
}
