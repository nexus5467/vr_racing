#ifndef R159_STITCH_INCLUDED
#define R159_STITCH_INCLUDED
// Chassis-space millimetre measurements expressed in metres. CAB3 ordinal,
// separate from the twelve gallery bays. x,z centre, half width and surface.
static const float4 R159Mats[18]={
 float4(.392,.150,.220,.208),float4(.353,-.052,.225,.437),float4(0,0,0,0),
 float4(.353,.229,.225,.336),float4(.353,.247,.225,.256),float4(0,0,0,0),
 float4(.353,.101,.225,.377),float4(.353,.105,.225,.396),float4(0,0,0,0),
 float4(.353,-.048,.225,.309),float4(.353,.241,.225,.256),float4(0,0,0,0),
 float4(.353,-.052,.225,.309),float4(.386,.472,.188,.249),float4(0,0,0,0),
 float4(.447,.497,.177,.249),float4(0,0,0,0),float4(.436,.522,.160,.463)
};
// Height of the door arm pad, its centre and half span, and the sill end of the console.
static const float4 R159Pads[18]={
 float4(.789,-.403,.247,.464),float4(.672,-.121,.265,.422),float4(0,0,0,0),
 float4(.672,.203,.265,.321),float4(.532,.126,.265,.241),float4(0,0,0,0),
 float4(.672,.076,.265,.362),float4(.692,.130,.265,.381),float4(0,0,0,0),
 float4(.592,-.086,.265,.294),float4(.532,.126,.265,.241),float4(0,0,0,0),
 float4(.592,-.086,.265,.294),float4(.730,.200,.298,.366),float4(0,0,0,0),
 float4(.756,.203,.316,.246),float4(0,0,0,0),float4(.908,.215,.264,.626)
};
float R159Bar(float d,float h,float px){
 return saturate(.5+(h-abs(d))/px)*saturate(2*h/px);
}
float R159Rounded(float2 q,float2 halfSize,float r){
 float2 d=abs(q)-halfSize+r;
 return length(max(0,d))+min(max(d.x,d.y),0)-r;
}
// Pressed gutter, soft lip and interrupted thread. Filter the thread towards
// its mean coverage as a stitch falls below a pixel in either headset eye.
float R159Cord(float d,float arc,float px){
 float stitch=lerp(.67,saturate(2.35-5*abs(frac(arc*145)-.5)),1-smoothstep(.001,.0036,px));
 float groove=R159Bar(d,.0017,px),lip=R159Bar(d-.0029,.0011,px);
 float thread=R159Bar(d-.007,.00093,px)*stitch;
 return 1-.49*groove+.27*lip+1.72*thread;
}
float3 R159Pile(float3 c,float2 q,float2 halfSize,float px,float sheen){
 float inset=-R159Rounded(q,halfSize,.044);
 float2 weave=frac(float2(q.x+.56*q.y,q.x-.56*q.y)*242);
 float nap=dot(abs(weave-.5)-.25,float2(.66,.59))*(1-smoothstep(.001,.0038,px));
 float bed=smoothstep(-.055,-.002,inset)*(1-smoothstep(-.002,.005,inset));
 float bound=R159Bar(inset-.010,.008,px);
 float pressure=1-smoothstep(.006,.105,inset);
 c*=1-.36*bed-.16*pressure+.19*sheen+nap;
 c*=1-.33*bound+.25*R159Bar(inset-.007,.0018,px);
 return c*R159Cord(inset-.014,q.x+q.y,px);
}
float3 R159Trim(float3 c,float3 p,int k,float3 n,float3 v,int model){
 float3 fw=fwidth(p);
 float px=max(.00021,max(fw.x,max(fw.y,fw.z)));
 int id=clamp(model,0,17);
 float4 mat=R159Mats[id],pad=R159Pads[id];
 float x=abs(p.x),h=p.y-mat.w;
 if(mat.w==0)return c;
 [branch] if(h<.011&&h>-.058&&x>.09&&(k==19||k==13||k==0||k==1)){
  float hz=id==0?.328:id==13?.294:id==15?.281:id==17?.301:.3205;
  float2 q=float2(x,p.z)-mat.xy;
  float3 carpet=R159Pile(c,q,float2(mat.z,hz),px,1-saturate(abs(dot(n,v))));
  // Sidewalls and front kick panel shelter the footwell. Preserve the
  // original rubber heel insert and shade the adjacent textile only.
  float well=smoothstep(.07,.202,x)*(1-smoothstep(mat.z+.008,mat.z+.17,q.x));
  float toe=smoothstep(hz-.15,hz+.07,q.y);
  return lerp(c,carpet,smoothstep(.24,.83,n.y))*(.64+.36*well)*(1-.31*toe);
 }
 [branch] if(k==0||k==1||k==6||k==15){
  float rise=p.y-pad.x;
  float2 q=float2(p.z-pad.y,rise+.034);
  if(x>.465&&abs(q.x)<pad.z+.09&&abs(q.y)<.19){
   float d=-R159Rounded(q,float2(pad.z-.012,.026),.022);
   float press=(1-smoothstep(.0,.092,abs(rise+.067)))*(1-smoothstep(pad.z-.05,pad.z+.065,abs(q.x)));
   c*=1-.36*press;
   c*=R159Cord(d,q.x+q.y,px);
  }
  if(x<.184&&p.y>mat.w-.021){
   float side=1-smoothstep(.111,.167,x);
   float z=p.z-(id==0?-.052:id<13?mat.y-.019:id==17?.363:mat.y-.206);
   float halfZ=id==0?.130:id<13?.268:.201;
   float y=p.y-pad.w;
   float edge=-R159Rounded(float2(z,y-.078),float2(halfZ-.011,.061),.032);
   float press=(1-smoothstep(-.01,.094,y))*(1-smoothstep(halfZ-.04,halfZ+.035,abs(z)));
   c*=1-.39*press*side;
   c*=lerp(1,R159Cord(edge,z+y,px),side*smoothstep(.031,.075,x));
  }
 }
 return c;
}
#endif
