#ifndef R151_CONTACT
#define R151_CONTACT
TEXTURE3D(_R151Cavities); SAMPLER(sampler_R151Cavities);
float _R151Strength;
float4 _R151Swing;
float R151Contact(float3 positionWS,int index,float2 body,float3 normalWS)
{
    // Offset towards free air. Flat faces do not darken themselves and both
    // eyes use the same stable, world-anchored contact field.
    float3 p=float3(body.x,positionWS.y-_R148Bays[index].y,body.y);
    float3 edge=min(p-float3(-.90,.10,-1.05),float3(.90,1.60,1.05)-p);
    float blend=smoothstep(.045,.157,min(min(edge.x,edge.y),edge.z))*_R151Strength;
    float result=1;
    [branch] if(blend>0){
        float s=positionWS.x>=0?1:-1;
        float3 normal=float3(-.374607*normalWS.x+.927184*s*normalWS.z,normalWS.y,
                             -.927184*s*normalWS.x-.374607*normalWS.z);
        float3 uv=(p+.034*normal-float3(-.90,.10,-1.05))/float3(1.80,1.50,2.10);
        uint id=(uint)index;
        uint3 cell=uint3(id%3u,(id/3u)%2u,id/6u);
        float ao=SAMPLE_TEXTURE3D_LOD(_R151Cavities,sampler_R151Cavities,(uv+cell)/float3(3,2,2),0).r;
        float opened=abs(index-_R151Swing.x)<.5?_R151Swing.y:0;
        // Opening a door exposes the side of the seat and the outer footwell to
        // the light bouncing off the plinth. Keep the deepest joints occluded.
        float spill=opened*smoothstep(.13,.61,p.x*_R151Swing.z)*
                    (1-smoothstep(.56,1.14,abs(p.z)))*(1-smoothstep(.73,1.21,p.y));
        float shade=smoothstep(.073,.745,ao);
        float ambient=1-.50*shade;
        result=lerp(1,ambient+.184*spill*(1-.73*shade),blend);
    }
    return result;
}
#endif
