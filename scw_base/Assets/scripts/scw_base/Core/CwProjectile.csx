/// <summary>Plays a velocity-gated surface bounce sound whenever a thrown grenade impacts a surface.</summary>
public sealed class CwGrenadeBounceAudio : Component
{
    public string BounceSound = "";
    private Vector3 _lastVel;
    private bool _hasVel;
    private float _lastBounceTime;

    protected override void OnFixedUpdate()
    {
        var rb = Components.Get<Rigidbody>();
        if ( rb == null ) return;

        var vel = rb.Velocity;
        if ( _hasVel && Time.Now - _lastBounceTime >= 0.14f && (vel - _lastVel).Length > 90f && !string.IsNullOrEmpty( BounceSound ) )
        {
            _lastBounceTime = Time.Now;
            Sound.Play( BounceSound, WorldPosition );
        }

        _lastVel = vel;
        _hasVel = true;
    }
}

/// <summary>Host-side fuse timer component for thrown CW projectiles (e.g. frag grenades) using real Source 2 Explosions.</summary>
public sealed class CwProjectileFuse : Component, Component.IDamageable.IEvents
{
    /// <summary>Goes off on the first hit. One that hits within 0.2 seconds of firing is a dud, so it cannot blow up in the shooter's face.</summary>
    public bool ExplodeOnImpact;
    public float FuseSeconds = 3f;
    public float Radius = 260f;
    public float Damage = 120f;
    public string ExplodeSound = "";
    public CwGrenadeEffect Effect;
    public GameObject Attacker;

    private float _elapsed;
    private bool _dud;
    private bool _exploding;

    void CheckImpact()
    {
        var body = Components.Get<Rigidbody>();
        if ( !body.IsValid() ) return;
        // Looks ahead over the coming step: afterwards it has already bounced off and there is nothing left to hit
        var step = body.Velocity * Time.Delta;
        var tr = Scene.Trace.Ray( WorldPosition, WorldPosition + step + step.Normal * 8f )
            .IgnoreGameObjectHierarchy( GameObject )
            .WithoutTags( "trigger", "playerclip" )
            .Run();
        if ( !tr.Hit ) return;

        if ( _elapsed < 0.2f )
        {
            _dud = true;
            // At launch speed it would skate across the whole map
            body.Velocity *= 0.15f;
            return;
        }
        WorldPosition = tr.HitPosition + tr.Normal * 12f;
        _elapsed = FuseSeconds;
    }

    [Rpc.Broadcast]
    void BroadcastExplodeSound( Vector3 pos, string explodeSound )
    {
        if ( Rpc.Caller != null && !Rpc.Caller.IsHost ) return;
        if ( !string.IsNullOrEmpty( explodeSound ) )
            Sound.Play( explodeSound, pos );
    }

    [Rpc.Broadcast]
    void BroadcastSmoke( Vector3 pos, float radius )
    {
        if ( Rpc.Caller != null && !Rpc.Caller.IsHost ) return;
        CwGrenadeEffects.Smoke( pos, radius );
    }

    [Rpc.Broadcast]
    void BroadcastFlash( PlayerController player, Vector2 seconds )
    {
        if ( Rpc.Caller != null && !Rpc.Caller.IsHost ) return;
        if ( !player.IsValid() || player.IsProxy ) return;
        // Someone who never held an SCW gun has nothing to draw the white with yet
        CwHud.Ensure( player.Scene );
        CwGrenadeEffects.Flash( seconds );
    }

    void FlashPlayers( Vector3 pos )
    {
        // Off the ground, but not through a ceiling or a shelf
        var light = Scene.Trace.Ray( pos, pos + Vector3.Up * 16f ).IgnoreGameObjectHierarchy( GameObject ).WithoutTags( "player", "trigger", "playerclip" ).Run().EndPosition;
        foreach ( var player in Scene.GetAllComponents<PlayerController>().ToArray() )
        {
            var seconds = CwGrenadeEffects.FlashTimes( player, light, Radius, GameObject ) * CwServerRules.Get( CwServerRules.FlashTime );
            if ( seconds.y > 0.2f ) BroadcastFlash( player, seconds );
        }
    }

    [Rpc.Broadcast]
    void BroadcastBlast( PlayerController player, float strength )
    {
        if ( Rpc.Caller != null && !Rpc.Caller.IsHost ) return;
        if ( player.IsValid() && !player.IsProxy ) CwGrenadeEffects.Blast( player, strength );
    }

    // Sandbox throws players on damage tagged as an explosion, on their own machine where this can't undo it
    void Component.IDamageable.IEvents.OnDamaging( Component.IDamageable.DamageEvent e )
    {
        if ( _exploding && WouldSurvive( e ) ) e.DamageInfo.Tags.Remove( "explosion" );
    }

    void Component.IDamageable.IEvents.OnDamaged( Component.IDamageable.DamageEvent e )
    {
        if ( _exploding ) e.DamageInfo.Tags.Add( "explosion" );
    }

    // The dead still fly
    static bool WouldSurvive( Component.IDamageable.DamageEvent e )
    {
        var player = e.Victim?.Components.Get<Player>();
        return player != null && player.Health + player.Armour - e.AcceptedDamage >= 1f;
    }

    protected override void OnFixedUpdate()
    {
        if ( !Networking.IsHost ) return;

        _elapsed += Time.Delta;
        if ( ExplodeOnImpact && !_dud ) CheckImpact();
        if ( _elapsed < FuseSeconds ) return;
        if ( _dud )
        {
            GameObject.Destroy();
            return;
        }

        var pos = WorldPosition;
        BroadcastExplodeSound( pos, ExplodeSound );

        if ( Effect != CwGrenadeEffect.Explode )
        {
            if ( Effect == CwGrenadeEffect.Smoke ) BroadcastSmoke( pos, Radius );
            else FlashPlayers( pos );
            GameObject.Destroy();
            return;
        }

        // The blast also pushes every body in reach, players included
        var players = Scene.GetAllComponents<PlayerController>().Where( x => x.Body.IsValid() ).ToArray();
        var velocities = players.Select( x => x.Body.Velocity ).ToArray();
        _exploding = true;
        Explosion.Spawn( new ExplosionEvent
        {
            // Not the weapon: the blast ignores its source, and the grenade's own collider would shield everyone from it
            Source = GameObject,
            Attacker = Attacker ?? GameObject,
            // Off the ground, or the smallest bump shields everyone behind it
            Position = ExplodeOnImpact ? pos : pos + Vector3.Up * 12f,
            Rotation = Rotation.Identity,
            Radius = Radius,
            Damage = Damage * CwServerRules.Get( CwServerRules.Explosion ),
            ForceScale = 1.2f
        } );
        _exploding = false;
        for ( int i = 0; i < players.Length; i++ )
            if ( players[i].IsValid() && players[i].Body.IsValid() ) players[i].Body.Velocity = velocities[i];

        if ( CwServerRules.IsOn( CwServerRules.BlastRinging ) )
        {
            foreach ( var player in players )
            {
                // Those it killed are gone by now
                if ( !player.IsValid() ) continue;
                float strength = CwGrenadeEffects.BlastStrength( player, pos + Vector3.Up * 12f, GameObject );
                if ( strength > 0.1f ) BroadcastBlast( player, strength );
            }
        }

        GameObject.Destroy();
    }
}
