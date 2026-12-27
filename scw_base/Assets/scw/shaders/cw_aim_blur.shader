// The engine's pp_blur, but only towards the edges of the screen

#include "sbox/pass.slangh"

Mode( Default );
Mode( Forward );

#include "sbox/post/shared.slangh"

struct VertexInput
{
    float3 vPositionOs : POSITION < Semantic( PosXyz ); >;
    float2 vTexCoord : TEXCOORD0 < Semantic( LowPrecisionUv ); >;
};

struct PixelInput
{
    float2 vTexCoord : TEXCOORD0;

	float4 vPositionPs : SV_Position;
	property float4 vPositionSs { get { return vPositionPs; } }
};

[shader( "vertex" )] PixelInput MainVs( VertexInput i )
{
    PixelInput o;
    
    o.vPositionPs = float4(i.vPositionOs.xy, 0.0f, 1.0f);
    o.vTexCoord = i.vTexCoord;
    return o;
}


#include "sbox/post/common.slangh"
#include "sbox/post/functions.slangh"
#include "sbox/procedural.slangh"

Texture2D g_tColorBuffer < Attribute( "ColorBuffer" ); SrgbRead( true ); >;

float flStrength< Attribute("Strength"); Default(1.0f); >;
float flDark< Attribute("Dark"); Default(0.0f); >;

[shader( "pixel" )] float4 MainPs( PixelInput i ) : SV_Target0
{
    float2 vScreenUv = ( i.vPositionSs.xy - g_vViewportOffset ) * g_vInvViewportSize;

    // 0 at the centre, 1 at the middle of each edge
    float flEdge = length( vScreenUv - 0.5f ) * 2.0f;
    float flMip = smoothstep( 0.55f, 1.25f, flEdge ) * 3.0f * flStrength;

    // A ring of samples hides the blocks of the lower mips
    float2 vStep = g_vInvViewportSize * exp2( flMip ) * 0.75f;
    float4 vColor = g_tColorBuffer.SampleLevel( g_sTrilinearMirror, vScreenUv, flMip ) * 0.2f;
    for ( int n = 0; n < 8; n++ )
    {
        float flAngle = n * 0.7853982f;
        vColor += g_tColorBuffer.SampleLevel( g_sTrilinearMirror, vScreenUv + float2( cos( flAngle ), sin( flAngle ) ) * vStep, flMip ) * 0.1f;
    }
    if ( flMip <= 0.0f ) vColor = g_tColorBuffer.SampleLevel( g_sTrilinearMirror, vScreenUv, 0 );
    // Squared, or the black would end in a hard rim
    float flLight = 1.0f - saturate( flDark * smoothstep( 0.4f, 1.25f, flEdge ) );
    vColor.rgb *= flLight * flLight;
    return vColor;
}
