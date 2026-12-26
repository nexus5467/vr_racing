#ifndef VRR_R148_DOOR
#define VRR_R148_DOOR
// Equal and opposite half spaces on the shell and the rotating panel.
// The local coordinates are fixed at the closed pose, including on the moving window.
float4x4 _R148Local;
float4 _R148Gate; // inner cut, sill, belt, roof
float4 _R148Edge; // hinge, rear edge, glass rake, signed side
float4 _R148Window;
float _R148Piece;
void R148Clip(float3 objectPoint){
    [branch] if(abs(_R148Piece)>.5){
        float3 q=mul(_R148Local,float4(objectPoint,1)).xyz;
        float h=saturate((q.y-_R148Gate.z)/max(.04,_R148Gate.w-_R148Gate.z));
        float lateral=q.x*_R148Edge.w-(_R148Gate.x-.081*h);
        float low=q.y-_R148Gate.y;
        float front=_R148Edge.x-q.z-h*_R148Edge.z-.075*saturate(1-low*5);
        float rear=q.z-_R148Edge.y-.17*saturate(1-low*2.25)-.048*h;
        // Frameless glass follows the hinge, roof trim and A-pillars stay fixed.
        float cap=_Tint.a<.99?_R148Window.w+.006:_R148Window.z+.053;
        // The open-top 812 has a painted belt cap, not a roof frame.
        // Carry the return lip and weatherstrip right up to the fixed A-pillar.
        if(_R148Window.w<0){
            cap=1.015;
            lateral=q.x*_R148Edge.w-.639;
            // Only the round speaker shares geometry with the fixed dash
            // switches. Its entire pod lies aft of z=-.105.
            if(abs(_R148Piece)>1.5)lateral=min(lateral,-.06-q.z);
            front=min(front,.291-q.z-.122*smoothstep(.864,.952,q.y));
        }else{
            float belt=smoothstep(_R148Window.z-.205,_R148Window.z-.012,q.y);
            float pane=saturate((q.y-_R148Window.z)/max(.1,_R148Window.w-_R148Window.z));
            float stop=lerp(_R148Edge.y,_R148Window.x-.012,belt);
            rear=min(rear,q.z-stop);
            front=lerp(front,_R148Window.y+.006-q.z-pane*_R148Edge.z,belt);
            lateral=lerp(lateral,q.x*_R148Edge.w-.49,belt);
            // The driver's instrument hood lives below the belt-line chrome.
            // It is on the same donor mesh as the exterior and quarter glass.
            if(_Pack.w==4 && q.z>.115 && q.y>.46)lateral=min(lateral,q.x*_R148Edge.w-_R148Gate.x-.055);
        }
        float depth=min(min(front,rear),min(lateral,min(low,cap-q.y)));
        // Mirror housings extend above the belt and forward of the hinge.
        float mx=q.x*_R148Edge.w;
        if(_R148Window.w<0){
            if(mx>.82 && q.y>.871 && q.y<1.037 && q.z>-.083 && q.z<.263)depth=1;
        }else if(mx>max(.792,_R148Gate.x+.144) && q.y>_R148Gate.z-.035 && q.y<_R148Gate.z+.177
                 && q.z>_R148Window.y-.181 && q.z<_R148Window.y+.097)depth=1;
        clip(sign(_R148Piece)*depth-.0008);
    }
}
#endif
