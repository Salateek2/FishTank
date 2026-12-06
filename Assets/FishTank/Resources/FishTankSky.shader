// Everything above the water line: a sparkling sea running back to the horizon, far-off islands,
// a bright sky with a glowing sun, puffy clouds drifting at different depths and gulls.
//
// Drawn on a big quad behind the scenery. For each pixel it works out where the view ray crosses the
// swimming plane (Z = 0): above the water surface there it paints, below it stays invisible, so the
// sky line always sits on the water line the fish swims up to.
//
// It reads the depth buffer so it knows what the scenery behind each pixel is: things above the water
// and near the front (a leaping fish, palms, the dock) stay; things under the water seen from above
// and far-off scenery the underwater fog has washed out are painted over.
Shader "FishTank/Sky"
{
    Properties
    {
        _WaterY ("Water Surface Y", Float) = 20
        _SeaHeight ("Far Sea Band Height", Float) = 1.1
        _KeepNear ("Keep Scenery Up To Z", Float) = 17
        _KeepFar ("Hide Scenery From Z", Float) = 21
        _CloudAmount ("Cloud Amount", Range(0, 1)) = 1
    }

    SubShader
    {
        // After the opaque scenery (so the depth texture is ready) but before other transparent
        // things, so splashes and bubbles still draw on top of the sky.
        Tags { "Queue" = "Transparent-1" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _WaterY;
            float _SeaHeight;
            float _KeepNear;
            float _KeepFar;
            float _CloudAmount;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            struct appdata { float4 vertex : POSITION; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float4 screen : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.screen = ComputeScreenPos(o.pos);
                return o;
            }

            // No sin() in the hash: on many GPUs sin of a large number loses precision and turns noise blocky.
            float hash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x),
                            lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                for (int k = 0; k < 4; k++) { v += a * noise(p); p = p * 2.03 + 1.7; a *= 0.5; }
                return v;
            }

            // ------------------------------------------------------------------ clouds

            // Puffy cumulus: separate clusters with flat bottoms and lumpy, rounded tops.
            float CloudDensity(float2 c, float base, float top, float seed)
            {
                float cluster = noise(float2(c.x * 0.06 + seed * 7.13, seed * 3.7));
                float hRel = (c.y - base) / (top - base);
                float lumps = fbm(c * float2(0.24, 0.3) + seed * 13.7);
                // Tallest in the middle of a cluster, thinning towards its ends; the underside is
                // cut off sharply, the top rounds off slowly into lumps.
                float v = hRel - 0.3;
                float shape = v < 0.0 ? v * 4.0 : -v * 0.8;
                return lumps * 1.0 + cluster * 0.9 + shape - 0.88;
            }

            // Returns colour in rgb and coverage in a.
            float4 CloudLayer(float2 c, float base, float top, float seed, float3 lit, float3 shade)
            {
                float d = CloudDensity(c, base, top, seed);
                float cover = smoothstep(0.0, 0.06, d);
                if (cover <= 0.0) return 0;
                // Light from above: the more cloud there is overhead, the deeper in shadow.
                float over = CloudDensity(c + float2(0.35, 0.7), base, top, seed);
                float inside = saturate(over * 5.0);
                float hRel = saturate((c.y - base) / (top - base));
                float3 col = lerp(lit, shade, saturate(inside * 0.75 + (1.0 - hRel) * 0.35));
                // A bright silver lining where the cloud thins out at the top.
                col += (1.0 - inside) * smoothstep(0.12, 0.0, d) * 0.15;
                return float4(col, cover);
            }

            // ------------------------------------------------------------------ far islands

            float IslandHeight(float x)
            {
                const float spacing = 24.0;
                float cell = floor(x / spacing);
                float f = x / spacing - cell;
                if (hash(float2(cell, 7.0)) < 0.3) return 0.0;
                float centre = 0.3 + 0.4 * hash(float2(cell, 3.0));
                float width = 0.1 + 0.16 * hash(float2(cell, 5.0));
                float height = 0.5 + 1.6 * hash(float2(cell, 9.0));
                float u = (f - centre) / width;
                float prof = saturate(1.0 - u * u);
                prof = pow(prof, 0.55) * height;
                prof *= 0.85 + 0.3 * noise(float2(x * 0.9, cell));
                return prof;
            }

            // ------------------------------------------------------------------ gulls

            float Gulls(float2 p, float camX, float t)
            {
                float ink = 0.0;
                for (int k = 0; k < 4; k++)
                {
                    float fk = (float)k;
                    const float span = 64.0;
                    float speed = 1.4 + 0.45 * fk;
                    float x = camX + (frac((hash(float2(fk, 1.0)) * span + t * speed - camX * 0.4) / span) - 0.5) * span;
                    float y = _WaterY + 3.0 + 1.5 * fk + 0.4 * sin(t * 0.6 + fk * 2.1);
                    float s = 0.38 - 0.05 * fk;
                    float2 q = (p - float2(x, y)) / s;
                    float ax = abs(q.x);
                    if (ax > 1.0) continue;
                    float flap = sin(t * 6.0 + fk * 1.9);
                    float wing = 0.5 * flap * ax + 0.32 * sin(ax * 3.1416);
                    float thick = 0.13 * (1.0 - 0.75 * ax) + 0.03;
                    ink = max(ink, smoothstep(thick, thick * 0.4, abs(q.y - wing)));
                }
                return ink;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 cam = _WorldSpaceCameraPos;
                float3 d = i.world - cam;
                // Where the view ray crosses the swimming plane.
                float2 p = cam.xy + d.xy * (-cam.z / max(d.z, 1e-4));
                float h = p.y - _WaterY;
                float t = _Time.y;

                // A gently rolling water line with a foamy crest.
                float wave = 0.12 * sin(p.x * 0.8 + t * 1.7) + 0.07 * sin(p.x * 1.9 - t * 2.4 + 1.3)
                           + 0.035 * sin(p.x * 4.3 + t * 3.1);
                float hw = h - wave;
                float edge = max(fwidth(h), 0.004);
                float above = smoothstep(-edge, edge, hw);
                if (above <= 0.0) return 0;

                // What the scenery behind this pixel is. The camera never turns, so the eye depth is
                // simply the distance along Z.
                float raw = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.screen.xy / i.screen.w);
                float eye = LinearEyeDepth(raw);
                if (eye < 0.5) eye = 1e4;   // no depth available: treat as open sky
                float3 scene = cam + d * (eye / max(d.z, 1e-4));
                float keep = (1.0 - smoothstep(_KeepNear, _KeepFar, scene.z))
                           * smoothstep(_WaterY - 0.4, _WaterY + 0.3, scene.y);
                float alpha = above * (1.0 - keep);
                if (alpha <= 0.0) return 0;

                float3 sunCol = float3(1.0, 0.92, 0.72);
                float2 sunPos = float2(cam.x * 0.98 + 6.0, _WaterY + 8.0);

                fixed3 col;
                if (hw < _SeaHeight)
                {
                    // ---------------------------------------------------------- the far sea
                    float v = saturate(hw / _SeaHeight);            // 0 at the water line, 1 at the horizon
                    float dist = 1.0 / (1.04 - v);                  // how far back across the sea
                    float sx = p.x - cam.x * 0.55;
                    float2 sea = float2(sx * 0.9 / dist, dist * 1.4);

                    col = lerp(float3(0.0, 0.45, 0.64), float3(0.42, 0.8, 0.9), pow(v, 1.5));
                    float ripple = noise(sea * float2(2.5, 3.0) + float2(t * 0.25, -t * 0.6));
                    col += (ripple - 0.5) * 0.12 * (1.0 - v);
                    float streak = smoothstep(0.6, 0.75, noise(float2(sx * 0.25 / dist + t * 0.1, dist * 5.0 - t * 0.8)));
                    col = lerp(col, float3(0.75, 0.95, 1.0), streak * 0.25 * (1.0 - v * 0.6));

                    // Sun glitter, strongest straight below the sun.
                    float glint = noise(float2(sx * 6.0 / dist, dist * 14.0 - t * 2.5));
                    glint = smoothstep(0.86, 0.95, glint);
                    float underSun = exp(-abs(p.x - sunPos.x) * 0.18);
                    col += glint * (0.4 + 1.6 * underSun) * sunCol;

                    // Haze where it meets the sky, foam on the crest of the near swell.
                    col = lerp(col, float3(0.86, 0.94, 0.95), smoothstep(0.75, 1.0, v) * 0.6);
                    float foam = smoothstep(0.09, 0.0, hw) * (0.7 + 0.3 * noise(float2(p.x * 3.0 - t * 1.2, t)));
                    col = lerp(col, float3(1.0, 1.0, 1.0), foam);
                }
                else
                {
                    // ---------------------------------------------------------- the sky
                    float hs = hw - _SeaHeight;
                    float up = saturate(hs / 11.0);
                    col = lerp(float3(1.0, 0.95, 0.84), float3(0.42, 0.78, 1.0), smoothstep(0.0, 0.14, up));
                    col = lerp(col, float3(0.08, 0.38, 0.92), smoothstep(0.1, 1.0, up));

                    // The sun: a hot disc with a wide warm glow and slowly turning rays.
                    float2 sd = p - sunPos;
                    float r = length(sd);
                    col += sunCol * (0.45 * exp(-r * 0.3) + 0.45 * exp(-r * 1.2));
                    float rays = pow(saturate(0.5 + 0.5 * sin(atan2(sd.y, sd.x) * 10.0 + t * 0.12)), 8.0);
                    col += sunCol * rays * exp(-r * 0.25) * 0.22;

                    // Far-off islands on the horizon.
                    float isle = IslandHeight(p.x - cam.x * 0.93);
                    float onIsle = smoothstep(isle, isle - edge * 2.0, hs) * step(0.01, isle);
                    float3 isleCol = lerp(float3(0.34, 0.6, 0.55), float3(0.6, 0.8, 0.78), saturate(hs / max(isle, 0.01)) * 0.5);
                    col = lerp(col, isleCol, onIsle);

                    // Two layers of clouds: small hazy ones far away, big bright ones closer.
                    float2 farC = float2(p.x - cam.x * 0.88 + t * 0.25, h);
                    float4 far = CloudLayer(farC, _SeaHeight + 2.0, _SeaHeight + 6.0, 1.0,
                        float3(1.0, 0.98, 0.95), float3(0.72, 0.8, 0.92));
                    far.rgb = lerp(far.rgb, col, 0.25);
                    col = lerp(col, far.rgb, far.a * _CloudAmount);

                    float2 nearC = float2(p.x - cam.x * 0.65 + t * 0.6, h);
                    float4 near = CloudLayer(nearC * 0.8, 5.5, 13.0, 5.0,
                        float3(1.08, 1.06, 1.02), float3(0.66, 0.74, 0.9));
                    col = lerp(col, near.rgb, near.a * _CloudAmount);

                    // The sun's core shines through everything.
                    col = lerp(col, float3(2.4, 2.2, 1.8), smoothstep(1.05, 0.9, r));

                    col = lerp(col, float3(0.18, 0.22, 0.3), Gulls(p, cam.x, t) * 0.9);
                }

                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
}
