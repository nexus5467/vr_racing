#ifndef VR_R13_MOTION
#define VR_R13_MOTION
float3 R13Rotate(float3 p,float3 axis,float a){
 float sn,cs;sincos(a,sn,cs);
 return cs*p+sn*cross(axis,p)+(1-cs)*dot(axis,p)*axis;
}
R10Data R13Vert(R10Vertex v){
 int k=(int)floor(v.uv.y);
 float3 p=v.p.xyz;
 if(k>0){
  float3 pivot=_R13Pivots[min(14,k)].xyz;
  float3 q=p-pivot;
  float3 axis=float3(1,0,0);
  float angle=0;
  if(k==1||k==2)angle=-(k==1?_R13Inputs.x*.229:_R13Inputs.y*.158);
  if(k==3){
    // Smooth the leather gaiter from the fixed mounting ring to the moving shaft.
    float weight=smoothstep(.004,_R13Selector.x>=13?.082:.046,q.y);
    p.xz+=_R13Motion.xy*_R13Selector.yz*weight;
  }
  if(k==4)angle=-.29*_R13Inputs.z;
  if(k==5){axis=float3(0,1,0);angle=-.82*_R13Motion.z;}
  if(k==6||k==7){
   axis=float3(0,1,0);
   float side=k==6?-1:1;
   angle=side*.21*max(0,side*_R13Inputs.w);
  }
  if(k==8){axis=normalize(float3(1,-.10,-.51));angle=-.61*_R13Inputs.x;}
  if(k==9||k==14){
   axis=float3(0,1,0);
   angle=k==9?.18*_R13Inputs.y:-.139*abs(_R13Inputs.w);
  }
  if(k==10)angle=-.22*_R13Motion.z;
  if(k>=11&&k<=13)p.y-=.0042*step(abs((k-12)-_R13Motion.w),.2);
  if(k!=3&&k<11){
   p=pivot+R13Rotate(q,axis,angle);
   v.normal=R13Rotate(v.normal,axis,angle);
  }
 }
 v.p.xyz=p;
 return R10Vert(v);
}
#endif
