#ifndef VRR_R155_PAINT
#define VRR_R155_PAINT
// Sample the existing base atlas just once in the calling shader. _R155Layer
// selects plain enamel, PG86, S34 or the 4x4. RGB is linear reflectance.
void R155Coat(float3 atlas,float3 tint,float2 uv,float coat,
               inout float3 paint,inout float metal){
    [branch] if(_R155Pigment.w>0){
        float amount=1;
        [branch] if(_R155Layer<1.5){
            paint=_R155Pigment.rgb;
        }else if(_R155Layer<3.5){
            // Both 2048 atlases reserve their bottom 410 rows for hardware.
            // PG86's white field goes to black at the stripe. The S34's
            // neutral 174/255 field goes to zero red in the blue graphics.
            // Subtract only the original base contribution, leaving the
            // filtered glyphs, logos, stripes and their edges in place.
            float base=_R155Layer<2.5?1:.423268;
            amount=saturate(atlas.r/base)*step(410.0/2048.0,frac(uv.y));
            paint=max(0,paint+amount*(_R155Pigment.rgb-tint*base));
        }else{
            // The 4x4's white sheet metal has a smoothness mask of 1. Its
            // arches and cargo liner have their own low, varying values.
            amount=smoothstep(.47,.79,coat)*smoothstep(.48,.96,atlas.r);
            paint=lerp(paint,atlas*_R155Pigment.rgb,amount);
        }
        metal=lerp(metal,_R155Pigment.w,amount);
    }
}
#endif
