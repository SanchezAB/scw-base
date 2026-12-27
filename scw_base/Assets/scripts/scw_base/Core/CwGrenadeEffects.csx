/// <summary>What smoke and flash grenades do on each player's own machine.</summary>
public static class CwGrenadeEffects
{
    public const float SmokeSeconds = 15f;
    public const float LongestFlash = 4.87f;
    public const float FullFlashDistance = 5f * CwMath.UnitsPerMetre;
    // Corner to corner, about a jerrycan
    const float SmallProp = 45f;

    // shortcut: a player who joins while smoke is out does not see it, make it a networked object if that matters
    public static void Smoke( Vector3 pos, float radius )
    {
        float seconds = SmokeSeconds * CwServerRules.Get( CwServerRules.SmokeTime );
        var go = new GameObject( true, "cw_smoke" );
        go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
        go.WorldPosition = pos + Vector3.Up * radius * 0.25f;

        var effect = go.Components.Create<ParticleEffect>();
        effect.MaxParticles = 220;
        effect.Lifetime = 6f;
        effect.Damping = 1.5f;
        effect.ApplyShape = true;
        effect.Scale = radius * 0.9f;
        effect.ApplyColor = true;
        effect.Tint = new Color( 0.5f, 0.5f, 0.52f, 1f );
        effect.ApplyAlpha = true;
        effect.Alpha = new ParticleFloat { Type = ParticleFloat.ValueType.Curve, Evaluation = ParticleFloat.EvaluationType.Life, CurveA = new Curve( new Curve.Frame( 0f, 0f ), new Curve.Frame( 0.15f, 0.8f ), new Curve.Frame( 0.7f, 0.7f ), new Curve.Frame( 1f, 0f ) ) };
        effect.ApplyRotation = true;
        effect.Roll = new ParticleFloat { Type = ParticleFloat.ValueType.Range, Evaluation = ParticleFloat.EvaluationType.Seed, ConstantA = 0f, ConstantB = 360f };

        var emitter = go.Components.Create<ParticleSphereEmitter>();
        emitter.Radius = radius * 0.5f;
        emitter.Velocity = 20f;
        emitter.Loop = false;
        emitter.Duration = seconds - 6f;
        emitter.Burst = 60f;
        emitter.Rate = 22f;

        var sprites = go.Components.Create<ParticleSpriteRenderer>();
        sprites.Sprite = Sprite.FromTexture( Texture.Load( "textures/particles/smoke/smoke_static_a.vtex" ) );
        sprites.Lighting = false;
        sprites.DepthFeather = 24f;

        var life = go.Components.Create<CwDestroyAfter>();
        life.Seconds = seconds + 1f;
        life.SmokeRadius = radius * 0.7f;
    }

    // Counter-Strike's times by how far you look away: seconds fully white (x), and until it is gone (y)
    static Vector2 FlashSeconds( float angle )
    {
        if ( angle < 53f ) return new Vector2( 1.88f, LongestFlash );
        if ( angle < 72f ) return new Vector2( 0.45f, 3.4f );
        return new Vector2( 0.1f, angle < 101f ? 1.95f : 0.95f );
    }

    /// <summary>Host: how long this blinds a player (x fully white, y in all), zero if not at all. Close by it does not matter where they look, but a wall always protects them.</summary>
    public static Vector2 FlashTimes( PlayerController player, Vector3 pos, float radius, GameObject grenade )
    {
        var eye = player.EyePosition;
        float distance = eye.Distance( pos );
        if ( distance > radius || !SeesFlash( player, eye, pos, grenade ) ) return Vector2.Zero;
        if ( distance <= FullFlashDistance ) return FlashSeconds( 0f );
        if ( SmokeBetween( player.Scene, eye, pos ) ) return Vector2.Zero;

        var forward = player.EyeAngles.ToRotation().Forward;
        return FlashSeconds( Vector3.GetAngle( forward, pos - eye ) ) * (1f - (distance - FullFlashDistance) / (radius - FullFlashDistance));
    }

    // Five points across the head, so a railing in front of one of them is not a wall
    static bool SeesFlash( PlayerController player, Vector3 eye, Vector3 pos, GameObject grenade )
    {
        var side = Vector3.Cross( (pos - eye).Normal, Vector3.Up ).Normal * 7f;
        foreach ( var offset in new[] { Vector3.Zero, side, -side, Vector3.Up * 5f, Vector3.Down * 7f } )
            if ( ClearLine( player, pos, eye + offset, grenade ) ) return true;
        return false;
    }

    static bool ClearLine( PlayerController player, Vector3 from, Vector3 to, GameObject grenade )
    {
        var hits = player.Scene.Trace.Ray( from, to )
            .IgnoreGameObjectHierarchy( grenade )
            .IgnoreGameObjectHierarchy( player.GameObject )
            .WithoutTags( "playercontroller", "player", "trigger", "playerclip" )
            .RunAll();
        foreach ( var tr in hits )
        {
            if ( !tr.Hit ) continue;
            bool glass = tr.Surface?.ResourceName?.Contains( "glass" ) ?? false;
            bool small = tr.GameObject.IsValid() && tr.GameObject.GetBounds().Size.Length < SmallProp;
            if ( !glass && !small ) return false;
        }
        return true;
    }

    static bool SmokeBetween( Scene scene, Vector3 eye, Vector3 pos )
    {
        var line = pos - eye;
        foreach ( var cloud in scene.GetAllComponents<CwDestroyAfter>() )
        {
            if ( cloud.SmokeRadius <= 0f || !cloud.IsThick ) continue;
            float along = Math.Clamp( Vector3.Dot( cloud.WorldPosition - eye, line ) / line.LengthSquared, 0f, 1f );
            if ( (eye + line * along).Distance( cloud.WorldPosition ) < cloud.SmokeRadius ) return true;
        }
        return false;
    }

    /// <summary>On the machine of the player who was hit.</summary>
    public static void Flash( Vector2 seconds )
    {
        var shared = CwWeaponBase.Shared;
        if ( Time.Now + seconds.y < shared.FlashUntil ) return;

        shared.FlashStart = Time.Now;
        shared.FlashWhiteUntil = MathF.Max( shared.FlashWhiteUntil, Time.Now + seconds.x );
        shared.FlashUntil = Time.Now + seconds.y;

        var camera = Game.ActiveScene?.Camera;
        if ( camera.IsValid() )
        {
            // Half size is enough for something this blurry
            shared.FlashPicture ??= Texture.CreateRenderTarget( "cw_flash", ImageFormat.RGBA8888, Screen.Size * 0.5f );
            camera.RenderToTexture( shared.FlashPicture );
        }

        // From here on the ringing is the flash's
        shared.BlastUntil = 0f;
        Ring( MathF.Min( 1f, 0.25f + 0.75f * seconds.y / LongestFlash ) );
    }

    static void Ring( float volume )
    {
        var shared = CwWeaponBase.Shared;
        shared.FlashRinging?.Stop( 0.1f );
        shared.FlashRinging = Sound.Play( "scw/sounds/flash_ring.sound" );
        if ( shared.FlashRinging != null ) shared.FlashRinging.Volume = volume;
    }

    /// <summary>Almost 1 while the screen is fully white, then down to 0.</summary>
    public static float FlashAmount()
    {
        var shared = CwWeaponBase.Shared;
        if ( Time.Now >= shared.FlashUntil ) return 0f;
        // Never quite 1 and never the same twice: in one session the white only appeared once it began to fade
        if ( Time.Now < shared.FlashWhiteUntil ) return 0.996f + 0.002f * Math.Clamp( (shared.FlashWhiteUntil - Time.Now) / 5f, 0f, 1f );
        return 0.996f * Math.Clamp( (shared.FlashUntil - Time.Now) / MathF.Max( 0.01f, shared.FlashUntil - shared.FlashWhiteUntil ), 0f, 1f );
    }

    /// <summary>Host: how hard an explosion hits a player's ears, 1 right next to it and 0 out of reach. A wall takes most of it.</summary>
    public static float BlastStrength( PlayerController player, Vector3 pos, GameObject grenade )
    {
        var eye = player.EyePosition;
        // Full within 5 m, gone by 12 m (39.37 units to the metre)
        float near = MathF.Min( 1f, (472f - eye.Distance( pos )) / (472f - 197f) );
        if ( near <= 0f ) return 0f;
        return SeesFlash( player, eye, pos, grenade ) ? near : near * 0.35f;
    }

    /// <summary>On the machine of the player who was close to it.</summary>
    public static void Blast( PlayerController player, float strength )
    {
        var shared = CwWeaponBase.Shared;
        float until = Time.Now + 1f + strength;
        if ( strength < BlastAmount() || until < shared.FlashUntil ) return;

        // It ends the ringing, and someone who never held an SCW gun does not have it yet
        CwHud.Ensure( player.Scene );
        shared.BlastPlayer = player;
        shared.BlastStart = Time.Now;
        shared.BlastUntil = until;
        shared.BlastStrength = strength;
        Ring( strength );
    }

    /// <summary>From the explosion's strength down to 0. Dying ends it, because the body goes with the player.</summary>
    public static float BlastAmount()
    {
        var shared = CwWeaponBase.Shared;
        if ( Time.Now >= shared.BlastUntil || !shared.BlastPlayer.IsValid() ) return 0f;
        return shared.BlastStrength * (shared.BlastUntil - Time.Now) / (shared.BlastUntil - shared.BlastStart);
    }

    public static void StopBlast()
    {
        var shared = CwWeaponBase.Shared;
        if ( shared.BlastUntil <= 0f ) return;
        shared.BlastUntil = 0f;
        shared.FlashRinging?.Stop( 0.1f );
    }

    /// <summary>Muffles the game's sounds, but not the bang itself.</summary>
    public static void UpdateMuffle()
    {
        var shared = CwWeaponBase.Shared;
        float amount = Time.Now - shared.FlashStart > 0.6f ? FlashAmount() : 0f;
        float blast = BlastAmount();
        if ( blast <= 0f ) StopBlast();
        else
        {
            if ( shared.FlashRinging != null ) shared.FlashRinging.Volume = blast;
            if ( Time.Now - shared.BlastStart > 0.15f ) amount = MathF.Max( amount, blast );
        }
        if ( amount <= 0f )
        {
            StopMuffle();
            return;
        }
        if ( shared.FlashMuffle == null )
        {
            shared.FlashMuffle = new Sandbox.Audio.LowPassProcessor();
            Sandbox.Audio.Mixer.FindMixerByName( "Game" )?.AddProcessor( shared.FlashMuffle );
        }
        shared.FlashMuffle.Cutoff = MathX.Lerp( 1f, 0.03f, amount );
    }

    public static void StopMuffle()
    {
        var shared = CwWeaponBase.Shared;
        if ( shared.FlashMuffle == null ) return;
        Sandbox.Audio.Mixer.FindMixerByName( "Game" )?.RemoveProcessor( shared.FlashMuffle );
        shared.FlashMuffle = null;
    }
}

public sealed class CwDestroyAfter : Component
{
    public float Seconds = 1f;
    /// <summary>Blocks flashes this far around it. 0 is no smoke.</summary>
    public float SmokeRadius;
    float _elapsed;

    public bool IsThick => _elapsed > 1f && _elapsed < Seconds - 3f;

    protected override void OnUpdate()
    {
        _elapsed += Time.Delta;
        if ( _elapsed >= Seconds ) GameObject.Destroy();
    }
}
