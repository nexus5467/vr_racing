Shader "VRRacing/R11/Heritage"
{
    Properties
    {
        _Data("Speed, revs, gear, trip", Vector) = (0,0,0,0)
        _Motion("Roll, pitch, slip, throttle", Vector) = (0,0,0,0)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+4" }
        Pass
        {
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "../Shaders/Light.hlsl"
   #include "R178Cabin.cginc"
   #include "../Shaders/R13Light.hlsl"
   #include "../Shaders/R14Surface.hlsl"
   TEXTURE2D(_R12Grain);SAMPLER(sampler_R12Grain);

            CBUFFER_START(UnityPerMaterial)
            float4 _Data, _Motion;
            CBUFFER_END
            float _R148Unlit;

            struct Vertex
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float2 finish : TEXCOORD1;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Fragment
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 local : TEXCOORD2;
                float2 uv : TEXCOORD3;
                float finish : TEXCOORD4;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Fragment Vert(Vertex input)
            {
                Fragment output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.world = TransformObjectToWorld(input.position.xyz);
                output.clip = TransformWorldToHClip(output.world);
                output.normal = TransformObjectToWorldNormal(input.normal);
                output.local = input.position.xyz;
                output.uv = input.uv;
                output.finish = input.finish.x;
                output.color = input.color;
                return output;
            }

            float Segment(float2 p, float2 a, float2 b)
            {
                float2 direction = b - a;
                return length(p - a - direction * saturate(dot(p-a, direction) / dot(direction, direction)));
            }

            float Digit(float2 p, int number)
            {
                int mask = number == 0 ? 63 : number == 1 ? 6 : number == 2 ? 91 : number == 3 ? 79 :
                           number == 4 ? 102 : number == 5 ? 109 : number == 6 ? 125 : number == 7 ? 7 :
                           number == 8 ? 127 : 111;
                float d = 1;
                if (mask & 1) d = min(d, Segment(p, float2(.22,.90), float2(.78,.90)));
                if (mask & 2) d = min(d, Segment(p, float2(.83,.56), float2(.83,.85)));
                if (mask & 4) d = min(d, Segment(p, float2(.83,.15), float2(.83,.44)));
                if (mask & 8) d = min(d, Segment(p, float2(.22,.10), float2(.78,.10)));
                if (mask & 16) d = min(d, Segment(p, float2(.17,.15), float2(.17,.44)));
                if (mask & 32) d = min(d, Segment(p, float2(.17,.56), float2(.17,.85)));
                if (mask & 64) d = min(d, Segment(p, float2(.22,.50), float2(.78,.50)));
                return 1 - smoothstep(.055, .112, d);
            }

            float Gear(float2 p)
            {
                if (_Data.z > 0) return Digit(p, (int)_Data.z % 10);
                float2 left = float2(.18, .12);
                float2 top = float2(.18, .87);
                float2 right = float2(.82, .12);
                float2 upper = float2(.82, .87);
                float d = Segment(p, left, top);
                if (_Data.z == 0)
                {
                    d = min(d, Segment(p, right, upper));
                    d = min(d, Segment(p, top, right));
                }
                else
                {
                    d = min(d, Segment(p, top, upper));
                    d = min(d, Segment(p, upper, float2(.82, .49)));
                    d = min(d, Segment(p, float2(.18, .49), float2(.82, .49)));
                    d = min(d, Segment(p, float2(.35, .49), right));
                }
                return 1 - smoothstep(.052, .105, d);
            }

            float Number(float2 p, int value, int digits)
            {
                float column = p.x * digits;
                int cell = (int)floor(column);
                if (cell < 0 || cell >= digits || p.y < 0 || p.y > 1) return 0;
                int place = digits - cell - 1;
                int divisor = place == 3 ? 1000 : place == 2 ? 100 : place == 1 ? 10 : 1;
                return Digit(float2(frac(column), p.y), (value / divisor) % 10);
            }

            // Five rows of three pixels, ordered from the top left.
            float Glyph(float2 p, int pattern)
            {
                if (any(p < 0) || any(p >= 1)) return 0;
                int column = (int)floor(p.x * 3);
                int row = min(4, (int)floor((1 - p.y) * 5));
                return (pattern >> (column + 3*row)) & 1;
            }

            float Label(float2 p, int4 pattern, int chars)
            {
                float column = p.x * chars;
                int character = (int)floor(column);
                if (character < 0 || character >= chars) return 0;
                return Glyph(float2((frac(column) - .12) / .76, p.y), pattern[character]);
            }

            float LabelAt(float2 uv, float2 corner, float2 extent, int4 text, int chars)
            {
                return Label((uv - corner) / extent, text, chars);
            }

            float BoxMask(float2 uv, float2 low, float2 high)
            {
                return step(low.x, uv.x) * step(low.y, uv.y) * step(uv.x, high.x) * step(uv.y, high.y);
            }

            float3 Dial(float2 uv, float3 ink, int kind)
            {
                float2 p = (uv - .5) * 2;
                float r = length(p);
                clip(1 - r);
                float tilt = atan2(p.x, p.y);
                float sweep = (tilt + 2.37) / 4.74;
                float spacing = abs(frac(sweep * 24 + .5) - .5);
                float major = 1 - step(.12, abs(frac(sweep * 6 + .5) - .5));
                float ticks = (1 - smoothstep(.06, .17, spacing)) * step(0, sweep) * step(sweep, 1);
                ticks *= smoothstep(lerp(.78, .67, major), lerp(.81, .72, major), r) * (1 - smoothstep(.89, .92, r));
                float amount = kind == 10 ? saturate(.5 + _Motion.z / 110) : kind == 13 ? _Data.y : _Motion.w;
                float angle = lerp(-2.37, 2.37, saturate(amount));
                float2 pointer = float2(sin(angle), cos(angle));
                float needle = 1 - smoothstep(.029, .048, Segment(p, -.17*pointer, .70*pointer));
                float hub = 1 - smoothstep(.076, .105, r);
                float3 face = lerp(float3(.011,.015,.017), ink * .65, ticks);
                float word = kind == 10
                    ? LabelAt(uv, float2(.29,.26), float2(.42,.14), int4(31183,29257,29847,4843), 4)
                    : kind == 13
                        ? LabelAt(uv, float2(.33,.26), float2(.34,.14), int4(23275,4843,23549,0), 3)
                        : LabelAt(uv, float2(.33,.26), float2(.34,.14), int4(9367,23533,23275,0), 3);
                face = lerp(face, ink * .56, word);
                return lerp(face, float3(.98,.25,.072), max(needle, hub));
            }

            float3 Grade(float2 uv, float3 ink)
            {
                float2 p = (uv-.5) * 2;
                float r = length(p);
                clip(1-r);
                float roll = radians(_Motion.x);
                float axis = p.y*cos(roll) + p.x*sin(roll) - clamp(_Motion.y / 38, -.8, .8);
                float3 color = axis > 0 ? float3(.045,.078,.080) : float3(.092,.063,.033);
                float marks = (1-smoothstep(.018,.039,abs(frac(axis*1.75+.5)-.5))) * (1-smoothstep(.35,.55,abs(p.x)));
                float horizon = 1-smoothstep(.020,.035,abs(axis));
                color = lerp(color, ink*.68, max(horizon, marks*.67));
                float left = Segment(p, float2(-.44,0), float2(-.17,0));
                float right = Segment(p, float2(.17,0), float2(.44,0));
                float marker = max(1-smoothstep(.02,.04,min(left,right)), 1-smoothstep(.024,.044,r));
                return lerp(color,float3(.98,.58,.17),marker);
            }

            float3 Panel(float2 uv, float3 ink, int kind)
            {
                float3 screen = float3(.012,.016,.016) * (.86 + .27*uv.y);
                if (kind == 15)
                {
                    float gear = Gear((uv - float2(.23,.13)) / float2(.54,.69));
                    float lamp = (1 - smoothstep(.038,.068, length((uv-float2(.11,.77)) * float2(1,.95)))) * step(abs(_Data.z), .1);
                    return screen + ink * gear + float3(.08,.70,.24)*lamp;
                }

                if (kind == 12)
                {
                    int hundredths = (int)clamp(floor(_Data.w * 100), 0, 9999);
                    float count = Number((uv-float2(.40,.15))/float2(.54,.66), hundredths, 4);
                    float dotInk = 1-smoothstep(.012,.028,length((uv-float2(.667,.20))*float2(1,.38)));
                    float labelInk = LabelAt(uv, float2(.065,.43), float2(.27,.28), int4(9367,23275,29847,4843),4);
                    return screen + ink * max(max(count,dotInk*.8),labelInk*.72);
                }

                float rev = kind == 11 ? _Data.y : _Motion.w;
                float2 row = (uv - float2(.055,.73)) / float2(.89,.18);
                float segment = floor(row.x * 14);
                float bar = BoxMask(row, 0, 1) * step(.15, frac(row.x * 14));
                float enabled = step(segment, rev * 14 - .16);
                float3 led = lerp(ink, float3(1,.095,.023), step(11, segment) * step(kind,11));
                screen += bar * lerp(ink*.11, led, enabled);
                int speed = (int)clamp(round(_Data.x), 0, 999);
                float speedInk = Number((uv-float2(.073,.158))/float2(.44,.47), speed, 3);
                float gearInk = Gear((uv-float2(.76,.16))/float2(.155,.46));
                float rule = BoxMask(uv, float2(.668,.145), float2(.678,.635));
                float unit = LabelAt(uv, float2(.074,.035), float2(.132,.089), int4(22109,23549,23533,0), 3);
                if (kind == 16)
                    unit = max(unit, LabelAt(uv, float2(.665,.035), float2(.132,.089), int4(9367,23533,23275,0), 3));
                return screen + ink * max(speedInk, unit*.52) + float3(1,.49,.16)*gearInk + ink*.23*rule;
            }

            float Hash(float2 cell)
            {
                float3 h = frac(cell.xyx * float3(.1031,.11369,.13787));
                h += dot(h, h.yzx + 19.19);
                return frac((h.x+h.y)*h.z);
            }

            float3 Surface(Fragment input, int kind)
            {
                float3 normal = normalize(input.normal);
                float3 viewDirection = normalize(GetCameraPositionWS() - input.world);
                if (dot(normal, viewDirection) < 0) normal = -normal;
                int textureClass=kind==2||kind==5?1:kind==4?2:0;
                R14Detail detail=R14Read(input.local,normal,textureClass,kind==3?.27:1);
                normal=detail.normal;
                float facing = saturate(dot(normal, viewDirection));
                float light = .37 + .39*saturate(.25 + normal.y) + .24*saturate(dot(normal, GetMainLight().direction));
                float3 coat = input.color.rgb*(1+detail.grain*.63);
                float2 weave = (input.local.xy + input.local.z*float2(.79,-.63)) * 590;
                float mask = 1 - smoothstep(.6,1.3,length(fwidth(weave)));
                float4 relief=SAMPLE_TEXTURE2D(_R12Grain,sampler_R12Grain,weave*.00732)-.5;
                float grit = relief.r;
                float reflected = .013;
                if (kind == 1 || kind == 3)
                {
                    float pattern = ((sin(weave.x * 1.65) * sin(weave.y * 1.75))*.5+.5)*mask;
                    coat *= 1 + relief.a*.38 + (pattern-.25)*(kind == 3 ? .19 : .12);
                    reflected = kind == 3 ? .047 : .009;
                }
                else if (kind == 2 || kind == 5)
                {
                    float lines = relief.g;
                    coat *= 1 + .27*lines;
                    reflected = kind == 2 ? .10 : .049;
                }
                else
                {
                    coat *= 1 + (kind == 0 ? .4 : .13)*grit;
                }

                reflected*=1-.53*detail.rough;
                float3 ambient = R144Trim();
                if(kind==1 || kind==0)coat=R14Soft(coat,normal,viewDirection,kind==1?1:0,ambient);
                float3 gloss = R10Env(reflect(-viewDirection, normal), kind == 2 ? 2.7 : 4.2);
                return (coat * light * (.55+.45*ambient) + gloss * reflected * (.41+.59*pow(1-facing, 2)))*R13Cabin(input.world,normal,viewDirection,0);
            }

            half4 Frag(Fragment input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                int kind = (int)round(input.finish);
                if (kind < 10) return half4(Surface(input, kind), 1);
                float3 reading;
                if (kind == 14) reading = Grade(input.uv, input.color.rgb);
                else if (kind == 10 || kind == 13 || kind == 17) reading = Dial(input.uv, input.color.rgb, kind);
                else reading = Panel(input.uv, input.color.rgb, kind);
                bool lens = kind == 10 || kind == 13 || kind == 14 || kind == 17;
                return half4(R178Lens(lerp(reading, float3(.006,.009,.012), _R148Unlit),input.uv,input.world,input.normal,lens), 1);
            }

            ENDHLSL
        }
    }
}
