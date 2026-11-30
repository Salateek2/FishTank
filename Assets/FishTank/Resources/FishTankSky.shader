// Clear blue sky with soft drifting clouds above the water line, unaffected by the underwater fog.
// Drawn on a big quad behind the scenery. For each pixel it works out where the view ray crosses
// the swimming plane (Z = 0): above the water surface there it paints sky, below it stays invisible,
// so the sky line always sits exactly on the water line the fish swims up to.
Shader "FishTank/Sky"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (0.68, 0.88, 1, 1)
        _Zenith ("Zenith", Color) = (0.12, 0.47, 0.95, 1)
        _WaterY ("Water Surface Y", Float) = 20
        _GradientHeight ("Gradient Height", Float) = 22
        _CloudAmount ("Cloud Amount", Range(0, 1)) = 0.8
    }

    SubShader
    {
        // Straight after the water surface, so the surface's tint never washes the sky out.
        Tags { "Queue" = "Transparent+1" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        ZWrite Off
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Horizon;
            fixed4 _Zenith;
            float _WaterY;
            float _GradientHeight;
            float _CloudAmount;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 world : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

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
                for (int k = 0; k < 4; k++) { v += a * noise(p); p *= 2.03; a *= 0.5; }
                return v;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 cam = _WorldSpaceCameraPos;
                float3 d = i.world - cam;
                // Where the view ray crosses the swimming plane.
                float2 p = cam.xy + d.xy * (-cam.z / max(d.z, 1e-4));
                float h = p.y - _WaterY;

                float edge = max(fwidth(h), 0.01);
                float alpha = smoothstep(0.0, edge * 1.5, h);

                float up = saturate(h / _GradientHeight);
                fixed3 col = lerp(_Horizon.rgb, _Zenith.rgb, pow(up, 0.6));
                // A bright haze right on the horizon.
                col += (1.0 - up) * (1.0 - up) * (1.0 - up) * 0.12;

                // Clouds scroll slower than the swimming plane so they read as far away.
                float2 cp = float2(cam.x * 0.35 + (p.x - cam.x) + _Time.y * 0.6, h);
                float n = fbm(cp * float2(0.045, 0.11));
                float cloud = smoothstep(0.52, 0.78, n) * smoothstep(3.0, 9.0, h) * _CloudAmount;
                col = lerp(col, fixed3(1, 1, 1), cloud * 0.9);

                return fixed4(saturate(col), alpha);
            }
            ENDCG
        }
    }
}
