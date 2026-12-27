// The eyepiece of a magnified scope. From outside it is dark coated glass that reflects its surroundings;
// behind it, the scope camera's picture with the reticle on top.
import sbox.surface.v1;

public struct CwScopeLens : ISurface
{
	[Sampler( Filter.Bilinear, Address.Clamp )] SamplerState LensClamp;

	[Attribute( "ScopeView" )] Texture2D g_tScopeView;
	[Attribute( "ScopeReticle" )] Texture2D g_tScopeReticle;
	// The part of the camera's picture the lens shows
	[Attribute( "ViewCrop" )] float g_flViewCrop = 1.0;
	// Turns the lens UVs upright: xy = row for u, zw = row for v
	[Attribute( "ReticleTint" )] float4 g_vReticleTint = float4( 1.0, 1.0, 1.0, 1.0 );
	[Attribute( "LensUv" )] float4 g_vLensUv = float4( 1.0, 0.0, 0.0, 1.0 );
	// How far the eye is off the optical axis, in lens radii
	[Attribute( "EyeOffset" )] float2 g_vEyeOffset = float2( 0.0, 0.0 );
	// 0 = the glass from outside, 1 = the picture
	[Attribute( "LensOpen" )] float g_flLensOpen = 0.0;

	public void Evaluate( SurfaceInput i, inout SurfaceOutput o )
	{
		float2 p = frac( i.Uv ) * 2.0 - 1.0;
		// A domed normal, so reflections bend across the lens instead of filling it evenly
		o.Normal = normalize( i.Normal + (p.x * i.TangentU + p.y * i.TangentV) * 0.45 );
		o.Albedo = float3( 0.16, 0.22, 0.34 );
		o.Metalness = 1.0;
		o.Roughness = 0.06;
		// A faint coating sheen, so it still reads as glass where there is little to reflect
		float sheen = saturate( 1.0 - length( p - float2( -0.35, -0.4 ) ) );
		o.Emission = float3( 0.012, 0.02, 0.04 ) * sheen * sheen;
	}

	public float4 Composite( float4 shaded, SurfaceOutput m, SurfaceInput i )
	{
		float2 p = frac( i.Uv ) * 2.0 - 1.0;
		p = float2( dot( p, g_vLensUv.xy ), dot( p, g_vLensUv.zw ) );
		float2 uv = p * 0.5 + 0.5;

		// A small lens on screen covers many texels per pixel: average them all, or fine lines flicker as the gun sways
		float2 dx = ddx( uv ) * 0.25, dy = ddy( uv ) * 0.25;
		float3 view = 0.0;
		float4 reticle = 0.0;
		for ( int x = 0; x < 4; x++ )
		for ( int y = 0; y < 4; y++ )
		{
			float2 at = uv + dx * (x - 1.5) + dy * (y - 1.5);
			view += g_tScopeView.SampleLevel( LensClamp, 0.5 + (at - 0.5) * g_flViewCrop, 0 ).rgb;
			float4 tap = g_tScopeReticle.SampleLevel( LensClamp, at, 0 );
			// Weighted by alpha, so the clear parts do not wash out the colour
			reticle += float4( tap.rgb * tap.a, tap.a );
		}
		view /= 16.0;
		reticle.rgb /= max( reticle.a, 0.0001 );
		// Lines thinner than a pixel would average out faint
		reticle.a = saturate( reticle.a / 16.0 * 1.8 );
		// The scope camera renders HDR without exposure: give it this view's, and the frame's tone curve and bloom then
		// treat it like the world around it. The reticle keeps its own brightness.
		view = lerp( view * i.ToneMapScale, reticle.rgb * g_vReticleTint.rgb, reticle.a );

		// The dark ring closes in from the side the eye drifts to
		float ring = 1.0 - smoothstep( 0.86, 0.98, length( p ) );
		float shadow = 1.0 - smoothstep( 0.8, 1.05, length( p + g_vEyeOffset ) );
		float3 picture = lerp( float3( 0.004, 0.005, 0.007 ), view, ring * shadow );
		return float4( lerp( shaded.rgb, picture, g_flLensOpen ), 1.0 );
	}
}
