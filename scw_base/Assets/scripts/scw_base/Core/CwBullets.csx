using System;

/// <summary>A straight piece of a bullet's flight, with the distance and damage it had at the start of it.</summary>
public sealed class CwPathPiece
{
    /// <summary>Two machines draw a different number of frames, so their copies of a bullet drift apart a little.</summary>
    private const float Slack = 8f;
    private const float SlackPerSecond = 10f;

    public Vector3 From;
    public Vector3 To;
    public float Distance;
    public float Damage;

    /// <summary>How far along this piece the point is, or below zero if the bullet did not pass it here.</summary>
    public float Passes( Vector3 point, float age )
    {
        var dir = (To - From).Normal;
        float along = Vector3.Dot( point - From, dir );
        // Hardly any room lengthwise, or someone behind a thin wall could be hit by a bullet it stopped
        if ( along < -2f || along > From.Distance( To ) + 2f ) return -1f;
        return (From + dir * along).Distance( point ) <= Slack + SlackPerSecond * age ? MathF.Max( 0f, along ) : -1f;
    }
}

/// <summary>Host: a player hit that the shooter saw.</summary>
public sealed class CwHitClaim
{
    public PlayerController Victim;
    public Vector3 At;
    public bool Head;
    public bool Settled;
}

/// <summary>One bullet in the air.</summary>
public sealed class CwBullet
{
    public CwWeaponBase Weapon;
    public GameObject Shooter;
    public GameObject Attacker;
    public Vector3 Origin;
    public Vector3 Position;
    public Vector3 Velocity;
    public float Drag;
    public float Gravity;
    public float Lifetime;
    public float Age;
    public float Distance;
    public float MaxPenetrationDistance;
    public float Damage;
    public float HeadshotMultiplier;
    /// <summary>Centimetres of concrete.</summary>
    public float Penetration;
    public bool Slug;
    /// <summary>Share of the penetration depth that is left.</summary>
    public float PenetrationLeft = 1f;
    public int Walls;
    public int Bounces;
    /// <summary>0 to 1, the same on every machine: a graze has to beat it to bounce.</summary>
    public float BounceRoll;
    /// <summary>Set on the host only: this copy does the damage.</summary>
    public bool Real;
    /// <summary>The gun's action number and the pellet's own, by which the shooter's machine and the host mean the same one.</summary>
    public int Shot;
    public int Pellet;
    /// <summary>The shooter's own copy, away from the host: reports which players it hits.</summary>
    public bool Reports;
    /// <summary>The host's copy of a remote player's bullet. Leaves players to the shooter's report, which has to fit this path. Null on all others.</summary>
    public List<CwPathPiece> Path;
    public CwHitClaim Claim;
    /// <summary>It went on past a player, unseen.</summary>
    public bool PastPlayer;
    /// <summary>When it stopped. Kept a moment longer for a report that is still on its way.</summary>
    public float SpentAt;
    /// <summary>From the eye, where bullets start, to the muzzle, where the tracer starts.</summary>
    public Vector3 TracerOffset;
    /// <summary>How far along the tracer was drawn last frame.</summary>
    public float TracerDrawn;
    public GameObject Tracer;
    public LineRenderer TracerLine;
    /// <summary>It already cracked past this player.</summary>
    public bool Heard;
}

/// <summary>A gunshot whose sound is still on its way here.</summary>
public sealed class CwFarShot
{
    public string Sound;
    public Vector3 From;
    public float At;
}

public sealed class CwBulletsState
{
    public CwBullets Instance;
}

/// <summary>
/// Flies this machine's copies of all SCW bullets: travel time, drop, drag, penetration and ricochets, with
/// CW 2.0's numbers (sh_bullets.lua and cw_physical_bullets.lua). Units are inches, so 39.37 to the metre.
/// </summary>
public sealed class CwBullets : Component
{
    private const float Gravity = 9.81f * CwMath.UnitsPerMetre;
    private const float Lifetime = 5f;
    private const float SpeedKept = 0.6f;
    private const float RicochetDamage = 0.75f;
    /// <summary>Cosine of the hit angle: flatter hits bounce, steeper ones go in.</summary>
    private const float GrazingDot = 0.26f;
    private const int MaxWalls = 4;
    private const int MaxBounces = 2;
    /// <summary>At the flattest angle, falling to none at GrazingDot.</summary>
    private const float BounceChance = 0.4f;
    private const float TracerJoins = 1500f;
    private const float TracerLength = 350f;
    private const float ReportSeconds = 1f;

    private static readonly CwBulletsState State = new();
    private readonly List<CwBullet> _bullets = new();
    private readonly List<CwFarShot> _shots = new();

    private static CwBullets Instance()
    {
        if ( !State.Instance.IsValid() )
        {
            var go = new GameObject( true, "cw_bullets" );
            go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
            State.Instance = go.Components.Create<CwBullets>();
        }
        return State.Instance;
    }

    /// <summary>Someone else's gunshot, heard once its sound has travelled here: from far away the bullet cracks past first.</summary>
    public static void HearShot( Scene scene, string sound, Vector3 from )
    {
        // A dedicated server has no camera
        if ( string.IsNullOrEmpty( sound ) || !scene.Camera.IsValid() ) return;
        Instance()._shots.Add( new CwFarShot { Sound = sound, From = from, At = Time.Now + scene.Camera.WorldPosition.Distance( from ) / CwNearMiss.SpeedOfSound } );
    }

    public static void Fire( CwWeaponBase weapon, Vector3 origin, Vector3 dir, int seed, CwEffectiveStats stats, bool tracer, bool real, string ammoId = null, int? shot = null )
    {
        var bullets = Instance()._bullets;
        var ammo = CwRegistry.GetAmmo( ammoId ?? weapon.Config.AmmoType );
        float range = ammo?.EffectiveRange ?? 16000f;
        // The same seed gives every machine the same pellets
        var random = new Random( seed );
        float turn = random.NextSingle() * MathF.Tau;
        for ( int i = 0; i < stats.Pellets; i++ )
        {
            bullets.Add( new CwBullet
            {
                Weapon = weapon,
                Shooter = weapon.Owner?.GameObject ?? weapon.AimIgnoreRoot,
                Attacker = weapon.DamageAttacker,
                Origin = origin,
                Position = origin,
                Velocity = (stats.Pellets > 1 ? CwWeaponBase.PelletDirection( dir, stats.PelletSpread, i, stats.Pellets, turn, random ) : dir) * stats.MuzzleVelocity * CwMath.UnitsPerMetre,
                // Half the speed is gone at the effective range
                Drag = 0.693f / range,
                Gravity = Gravity * CwServerRules.Get( CwServerRules.BulletDrop ),
                // Slow bullets get longer, so they reach as far
                Lifetime = Lifetime / MathF.Min( 1f, CwServerRules.Get( CwServerRules.BulletSpeed ) ),
                MaxPenetrationDistance = range * 0.5f,
                Damage = stats.Damage * (weapon.HeldByNpc ? CwServerRules.Get( CwServerRules.NpcDamage ) : 1f),
                HeadshotMultiplier = stats.HeadshotMult,
                Penetration = stats.Penetration,
                Slug = stats.IsSlug,
                Real = real,
                Shot = shot ?? weapon.AmmoAction,
                Pellet = i,
                Reports = !weapon.IsProxy && !Networking.IsHost,
                Path = real && weapon.IsProxy ? new List<CwPathPiece>() : null,
                // Pellets never bounce
                BounceRoll = stats.Pellets > 1 ? 1f : random.NextSingle(),
                TracerOffset = weapon.GetVisualMuzzle( origin ) - origin,
                Tracer = tracer && i == 0 ? NewTracer() : null,
            } );
        }
    }

    protected override void OnUpdate()
    {
        for ( int i = _shots.Count - 1; i >= 0; i-- )
        {
            if ( Time.Now < _shots[i].At ) continue;
            Sound.Play( _shots[i].Sound, _shots[i].From );
            _shots.RemoveAt( i );
        }

        for ( int i = _bullets.Count - 1; i >= 0; i-- )
        {
            var bullet = _bullets[i];
            var from = bullet.Position;
            var velocity = bullet.Velocity;
            float flown = bullet.Distance;
            bool flying = Step( bullet, Time.Delta );
            CwNearMiss.Check( Scene, bullet, from, velocity, flown );
            if ( flying )
            {
                DrawTracer( bullet );
                continue;
            }
            if ( bullet.Tracer.IsValid() ) bullet.Tracer.Destroy();
            _bullets.RemoveAt( i );
        }
    }

    protected override void OnDestroy()
    {
        foreach ( var bullet in _bullets )
            if ( bullet.Tracer.IsValid() ) bullet.Tracer.Destroy();
    }

    /// <summary>Host: takes a shooter's report of a player hit, one for each bullet. It waits until the host's copy has got that far.</summary>
    public static void Claim( CwWeaponBase weapon, int shot, int pellet, CwHitClaim claim )
    {
        if ( !State.Instance.IsValid() ) return;
        var bullet = State.Instance._bullets.Find( x => x.Path != null && x.Claim == null && x.Weapon == weapon && x.Shot == shot && x.Pellet == pellet );
        if ( bullet == null ) return;
        bullet.Claim = claim;
        Settle( bullet );
    }

    private static void Settle( CwBullet b )
    {
        var claim = b.Claim;
        if ( claim == null || claim.Settled || !claim.Victim.IsValid() ) return;

        foreach ( var piece in b.Path )
        {
            float along = piece.Passes( claim.At, b.Age );
            if ( along < 0f ) continue;

            claim.Settled = true;
            CwWeaponBase.Shared.RaiseHitObject( claim.Victim.GameObject );
            var target = claim.Victim.Components.Get<IDamageable>( FindMode.EverythingInSelfAndAncestors );
            if ( target == null ) return;
            var dir = (piece.To - piece.From).Normal;
            var info = new DamageInfo { Damage = piece.Damage, Position = claim.At, Normal = -dir, Impulse = dir * 100f };
            Hurt( b, target, info, piece.Distance + along, claim.Head );
            return;
        }
    }

    /// <summary>The velocity after this much more flight.</summary>
    public static Vector3 Fly( Vector3 velocity, float drag, float gravity, float time )
        => velocity / (1f + drag * velocity.Length * time) + Vector3.Down * gravity * time;

    /// <returns>False once the bullet is done with.</returns>
    private bool Step( CwBullet b, float time )
    {
        if ( b.SpentAt > 0f ) return Time.Now - b.SpentAt < ReportSeconds;

        bool flies = Advance( b, time );
        Settle( b );
        if ( flies || b.Path == null ) return flies;

        if ( b.Tracer.IsValid() ) b.Tracer.Destroy();
        b.SpentAt = Time.Now;
        return true;
    }

    /// <returns>False once the bullet is spent.</returns>
    private bool Advance( CwBullet b, float time )
    {
        b.Age += time;
        if ( b.Age > b.Lifetime ) return false;

        b.Velocity = Fly( b.Velocity, b.Drag, b.Gravity, time );

        // A step can cross several surfaces, but walls, bounces and the one player to go past run out
        for ( int hits = 0; hits <= MaxWalls + MaxBounces + 1; hits++ )
        {
            var tr = BulletTrace( b, b.Position, b.Position + b.Velocity * time );
            b.Path?.Add( new CwPathPiece { From = b.Position, To = tr.EndPosition, Distance = b.Distance, Damage = b.Damage } );
            b.Distance += tr.Distance;
            if ( !tr.Hit )
            {
                b.Position = tr.EndPosition;
                return true;
            }
            time *= 1f - tr.Fraction;
            if ( !HitSurface( b, tr ) ) return false;
        }
        return false;
    }

    private static readonly string[] NotHit = { "playercontroller", "trigger", "playerclip", "textscreen_grab" };
    private static readonly string[] NotHitPastPlayer = { "player", "playercontroller", "trigger", "playerclip", "textscreen_grab" };

    private SceneTraceResult BulletTrace( CwBullet b, Vector3 from, Vector3 to )
        => Scene.Trace.Ray( from, to )
            .IgnoreGameObjectHierarchy( b.Shooter )
            .WithoutTags( b.PastPlayer ? NotHitPastPlayer : NotHit )
            .UseHitboxes()
            .Run();

    // The trace's own tags are those of the shape, not of the hitbox
    private static bool IsHead( SceneTraceResult tr ) => tr.Hitbox?.Tags.Has( "head" ) ?? false;

    /// <returns>True if the bullet flies on, through the surface or off it.</returns>
    private bool HitSurface( CwBullet b, SceneTraceResult tr )
    {
        if ( !b.PastPlayer ) BaseCombatWeapon.ImpactEffect( tr );
        if ( tr.GameObject == null ) return false;

        var victim = tr.Hitbox != null ? tr.GameObject.Components.Get<PlayerController>( FindMode.EverythingInSelfAndAncestors ) : null;
        if ( b.Path != null && victim.IsValid() )
        {
            // Here the shooter may have hit nobody, or someone further on, so the damage waits for their report
            b.PastPlayer = true;
            b.Position = tr.HitPosition;
            if ( b.Tracer.IsValid() ) b.Tracer.Destroy();
            return true;
        }
        if ( b.Reports && victim.IsValid() && b.Weapon.IsValid() ) b.Weapon.RpcClaimHit( b.Shot, b.Pellet, victim, tr.HitPosition, IsHead( tr ) );

        var dir = b.Velocity.Normal;
        var damageable = tr.GameObject.Components.Get<IDamageable>( FindMode.EverythingInSelfAndAncestors );
        if ( b.Real ) Damage( b, tr, damageable, dir );
        // As in CW 2.0, bodies stop bullets
        if ( tr.Hitbox != null ) return false;

        float steepness = -Vector3.Dot( dir, tr.Normal );
        var material = CwWallMaterials.For( tr.Surface );
        if ( b.Distance > b.MaxPenetrationDistance ) return false;

        if ( steepness > GrazingDot ) return CwServerRules.IsOn( CwServerRules.Walls ) && b.Walls < MaxWalls && GoThrough( b, tr, dir, material );
        if ( !CwServerRules.IsOn( CwServerRules.Ricochet ) || b.Bounces >= MaxBounces || !material.Bounces || b.BounceRoll >= BounceChance * (1f - steepness / GrazingDot) ) return false;

        b.Bounces++;
        b.Damage *= RicochetDamage;
        b.Position = tr.HitPosition + tr.Normal * 0.5f;
        b.Velocity = (dir + tr.Normal * steepness * 3f).Normal * b.Velocity.Length * SpeedKept;
        return true;
    }

    private bool GoThrough( CwBullet b, SceneTraceResult tr, Vector3 dir, CwWallMaterial material )
    {
        float full = b.Penetration * material.Depth / 2.54f;
        float depth = full * b.PenetrationLeft;
        if ( depth < 0.05f ) return false;

        // Traced back from a little deeper each time, so it finds this wall's far side and not that of something behind it
        for ( float reach = 0.5f; ; reach *= 2f )
        {
            var back = Scene.Trace.Ray( tr.HitPosition + dir * MathF.Min( reach, depth ), tr.HitPosition )
                .IgnoreGameObjectHierarchy( b.Shooter )
                .WithoutTags( "player", "playercontroller", "trigger", "playerclip", "textscreen_grab" )
                .Run();
            if ( back.Hit && !back.StartedSolid && Vector3.Dot( back.Normal, dir ) > 0f )
            {
                BaseCombatWeapon.ImpactEffect( back );
                float used = Vector3.Dot( back.HitPosition - tr.HitPosition, dir ) / full;
                b.Walls++;
                b.PenetrationLeft -= used;
                b.Damage *= 1f - 0.8f * used;
                b.Velocity *= 1f - 0.6f * used;
                b.Position = back.HitPosition + dir * 0.1f;
                return true;
            }
            // Thicker than the bullet gets, or a map wall without a far side
            if ( reach >= depth ) return false;
        }
    }

    private static void Damage( CwBullet b, SceneTraceResult tr, IDamageable target, Vector3 dir )
    {
        CwWeaponBase.Shared.RaiseHitObject( tr.GameObject );
        if ( target == null ) return;

        var info = new DamageInfo { Damage = b.Damage, Position = tr.HitPosition, Normal = tr.Normal, Hitbox = tr.Hitbox, Impulse = dir * 100f };
        Hurt( b, target, info, b.Distance, IsHead( tr ) );
    }

    /// <summary>Deals the bullet's damage, given what it still had before counting the distance flown.</summary>
    private static void Hurt( CwBullet b, IDamageable target, DamageInfo info, float distance, bool headshot )
    {
        // Slower bullets hurt less. Walls and bounces have their own damage loss, so only the flight counts here.
        float kept = MathF.Pow( MathF.Exp( -b.Drag * distance ), 1.35f );
        // Meets the 12 gauge curve at 50 m, then 40% at 100 m and 28% at 200 m
        if ( b.Slug ) kept = MathF.Max( kept, MathF.Pow( 1f + distance / (28f * CwMath.UnitsPerMetre), -0.6f ) );
        info.Damage *= MathF.Max( 0.2f, kept ) * (headshot ? b.HeadshotMultiplier : 1f);
        info.Attacker = b.Attacker;
        info.Weapon = b.Weapon.IsValid() ? b.Weapon.GameObject : null;
        info.Origin = b.Origin;
        CwWeaponBase.Shared.Deal( target, info );
        if ( b.Weapon.IsValid() ) b.Weapon.RpcConfirmHit( headshot );
    }

    private static GameObject NewTracer()
    {
        var go = new GameObject( true, "cw_tracer" );
        go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
        return go;
    }

    /// <summary>Thin next to the eye, and at least a pixel or two wide far away.</summary>
    private float TracerWidth( Vector3 point )
    {
        float distance = Scene.Camera.WorldPosition.Distance( point );
        return MathF.Max( MathF.Min( 0.6f, distance * 0.006f ), distance * 0.0015f );
    }

    private void DrawTracer( CwBullet b )
    {
        if ( !b.Tracer.IsValid() || Scene.Camera == null ) return;
        if ( b.TracerLine == null )
        {
            b.TracerLine = b.Tracer.Components.Create<LineRenderer>();
            b.TracerLine.UseVectorPoints = true;
            b.TracerLine.Lighting = false;
            b.TracerLine.CastShadows = false;
            b.TracerLine.Opaque = false;
            var glow = new Color( 1.6f, 0.75f, 0.2f, 1f );
            b.TracerLine.Color = new Gradient( new Gradient.ColorFrame( 0f, glow.WithAlpha( 0f ) ), new Gradient.ColorFrame( 1f, glow ) );
        }

        var head = b.Position + b.TracerOffset * MathF.Max( 0f, 1f - b.Distance / TracerJoins );
        // From where it was last frame, so the first streak starts at the muzzle however far the bullet got
        float back = MathF.Max( 0f, MathF.Min( b.TracerDrawn, b.Distance - TracerLength ) );
        var tail = b.Position - b.Velocity.Normal * (b.Distance - back) + b.TracerOffset * MathF.Max( 0f, 1f - back / TracerJoins );
        b.TracerDrawn = b.Distance;
        b.TracerLine.Width = new Curve( new Curve.Frame( 0f, TracerWidth( tail ) ), new Curve.Frame( 1f, TracerWidth( head ) ) );
        b.TracerLine.VectorPoints = new List<Vector3> { tail, head };
    }
}
