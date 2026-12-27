/// <summary>
/// Host: applies the SCW menu rules to every way Sandbox can spawn an SCW weapon, refuses damage claimed for one, and arms
/// new NPCs with the SCW gun their spawner picked. Sandbox's own picker only offers weapons with a .sent file.
/// </summary>
public sealed class CwSpawnGate : Component, Global.ISpawnEvents, Component.IDamageable.IEvents
{
    // Every s&box weapon lets its holder's machine report hits with any damage it likes (BaseCombatWeapon.ClaimShot). SCW never uses that.
    // shortcut: props raise no event, so they can still be hurt that way. A game with C# code can override OnValidateShotClaim.
    void Component.IDamageable.IEvents.OnDamaging( Component.IDamageable.DamageEvent e )
    {
        if ( !CwWeaponBase.Shared.Dealing && e.DamageInfo.Weapon.IsValid() && e.DamageInfo.Weapon.Components.Get<CwWeaponBase>( FindMode.EverythingInSelf ) != null ) e.Cancelled = true;
    }

    public void OnSpawn( Global.ISpawnEvents.SpawnData e )
    {
        var prefab = (e.Spawner as EntitySpawner)?.Prefab;
        if ( prefab?.Components.Get<CwAttachmentItem>( FindMode.EverythingInSelfAndDescendants ) != null && !CwServerRules.CanUseMenu( e.Player ) ) e.Cancelled = true;
        var weapon = prefab?.Components.Get<CwWeaponBase>( FindMode.EverythingInSelfAndDescendants );
        if ( weapon != null && !CwServerRules.CanTakeFromMenu( e.Player, weapon ) ) e.Cancelled = true;
    }

    /// <summary>The gun prefab each player picked for their NPCs, by connection id. Until the session ends.</summary>
    [Sync( SyncFlags.FromHost )]
    public NetDictionary<string, string> NpcGuns { get; set; } = new();

    private readonly Dictionary<Sandbox.Npcs.BaseCombatNpc, GameObject> _toArm = new();

    public static CwSpawnGate Current() => CwServerRules.Shared.Instance.IsValid() ? CwServerRules.Shared.Instance.Components.Get<CwSpawnGate>() : null;

    public static string NpcGunOf( Connection player )
    {
        var gate = Current();
        return gate != null && player != null && gate.NpcGuns.TryGetValue( player.Id.ToString(), out var path ) ? path : "";
    }

    public static CwWeaponBase FindNpcGun( string path )
    {
        var prefab = string.IsNullOrEmpty( path ) ? null : GameObject.GetPrefab( path );
        var gun = prefab?.Components.Get<CwWeaponBase>( FindMode.EverythingInSelfAndDescendants );
        return gun != null && gun.IsGun && gun.UsableByNpcs ? gun : null;
    }

    /// <param name="path">A gun's prefab, or empty for what the NPC comes with.</param>
    [Rpc.Host]
    public static void RequestNpcGun( string path )
    {
        CwServerRules.EnsureOnHost();
        var player = Rpc.Caller ?? Connection.Local;
        if ( string.IsNullOrEmpty( path ) ) Current().NpcGuns.Remove( player.Id.ToString() );
        else if ( FindNpcGun( path ) != null ) Current().NpcGuns[player.Id.ToString()] = path;
    }

    public void OnPostSpawn( Global.ISpawnEvents.PostSpawnData e )
    {
        var path = NpcGunOf( e.Player );
        var gun = FindNpcGun( path );
        if ( gun == null || !CwServerRules.CanTakeFromMenu( e.Player, gun ) ) return;

        foreach ( var go in e.Objects )
            foreach ( var npc in go.Components.GetAll<Sandbox.Npcs.BaseCombatNpc>( FindMode.EverythingInSelfAndDescendants ) )
                // As in Sandbox, an NPC with a fixed weapon keeps it
                if ( npc.WeaponChoices != null && npc.WeaponChoices.Count > 0 ) _toArm[npc] = GameObject.GetPrefab( path );
    }

    protected override void OnUpdate()
    {
        if ( _toArm.Count == 0 ) return;
        foreach ( var npc in _toArm.Keys.ToArray() )
        {
            // Swapped before it holds its first weapon, other players would never see the new one
            if ( npc.IsValid() && !(npc.Weapon.IsValid() && npc.Weapon.IsActive) ) continue;
            if ( npc.IsValid() ) npc.ArmWith( _toArm[npc] );
            _toArm.Remove( npc );
        }
    }
}
