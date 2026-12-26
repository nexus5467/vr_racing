#ifndef VRR_R154_LIVERY
#define VRR_R154_LIVERY
// Closed-pose RallyHatchback_Body coordinates, in metres. Apply to the
// pigment before normal, pearl, metallic flake and clear-coat lighting.
float R154Ink(float d,float aa){return saturate(.5-d/aa);}
float R154Cut(float2 p,float2 halfSize,float bevel){
    float2 d=abs(p)-halfSize;
    return max(max(d.x,d.y),.707107*(d.x+d.y+bevel));
}
float R154Number(float2 q){
    // Condensed, chamfered numerals. Common stem width and cap height;
    // the six has an open throat and a smaller lower counter.
    float2 a=q+float2(.107,0),b=q-float2(.107,0);
    float zero=max(R154Cut(a,float2(.091,.148),.041),
                  -R154Cut(a,float2(.036,.096),.013));
    float six=R154Cut(b,float2(.091,.148),.041);
    float throat=max(-b.x-.036,abs(b.y-.066)-.033);
    float counter=R154Cut(b+float2(0,.057),float2(.036,.039),.012);
    six=max(six,-min(throat,counter));
    return min(zero,six);
}
float3 R154Livery(float3 p,float stripe,float4 pigment){
    const float3 white=float3(.826,.865,.915);
    const float3 navy=float3(.007,.019,.067);
    const float3 blue=float3(.009,.098,.665);
    const float3 orange=float3(.99,.177,.012);
    float3 pixel=fwidth(p);
    float aa=clamp(max(pixel.x,max(pixel.y,pixel.z)),.00045,.16);
    float x=abs(p.x);
    // Preserve the authored twin inlays. A narrow navy inner edge and
    // orange pin line follow each stripe across the bonnet and roof.
    // Change the ground only. The 06, borders and pinstripes retain their inks.
    float3 c=pigment.w>0?pigment.rgb:white;
    [branch] if(stripe>.5){
        float3 band=lerp(navy,blue,R154Ink(.091-x,aa));
        c=lerp(band,orange,R154Ink(abs(x-.184)-.005,aa));
    }else{
        float aft=-p.z;
        // A folded sweep rises from the sill over the rear wheel, turns down
        // around the tail and leaves the centre of the hatch clear.
        float run=max(0,aft+.39);
        float upper=.348+.48*run-1.32*max(0,aft-1.58)-1.08*max(0,.81-x);
        float sweep=p.y-upper;
        float side=R154Ink(.392-x,aa);
        float wrap=R154Ink(sweep,aa)*side;
        float3 ribbon=lerp(navy,blue,R154Ink(-sweep-.176-.09*run,aa));
        float split=p.y-.277-.287*max(0,aft-.08);
        ribbon=lerp(ribbon,navy,R154Ink(split,aa));
        ribbon=lerp(ribbon,white,R154Ink(abs(split-.034)-.009,aa));
        c=lerp(c,ribbon,wrap);
        float slash=aft-.80*p.y;
        float marks=min(abs(slash-.038),abs(slash-.116));
        c=lerp(c,white,R154Ink(marks-.014,aa)*wrap);
        c=lerp(c,orange,R154Ink(abs(sweep-.029)-.011,aa)*side*
                           R154Ink(max(-.52-aft,aft-1.53),aa));
        // The outer corners of the front valance and rear bumper carry the
        // same two colours. Do not project the graphics onto the wheel wells.
        float lip=max(1.58-abs(p.z),p.y-.278-.36*max(0,x-.54));
        c=lerp(c,navy,R154Ink(lip,aa));
        float hook=abs(x-.65-.48*(p.y-.27));
        c=lerp(c,orange,R154Ink(max(lip,hook-.028),aa));
        // Both door numbers read left-to-right from outside. The front
        // handle, window seals and R148 hinged panel cut lie outside the plate.
        [branch] if(x>.68&&abs(p.z-.203)<.47&&abs(p.y-.599)<.35){
            float h=p.y-.599;
            float2 q=float2((p.z-.203)*sign(p.x)-.112*h,h);
            float frame=R154Cut(q,float2(.259,.212),.046);
            c=lerp(c,white,R154Ink(frame-.012,aa));
            c=lerp(c,navy,R154Ink(frame,aa));
            float tab=max(frame,max(.180-h,q.x-.067));
            c=lerp(c,orange,R154Ink(tab,aa));
            float bar=max(frame,max(.180-h,.082-q.x));
            c=lerp(c,blue,R154Ink(bar,aa));
            c=lerp(c,white,R154Ink(R154Number(q+float2(0,.015)),aa));
        }
    }
    return c;
}
#endif
