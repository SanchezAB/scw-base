using System;

/// <summary>
/// Shared mutable runtime state for CW weapons and the customization menu.
/// </summary>
public sealed class CwSharedState
{
    public Func<GameObject, bool> ExternalFireBlockPredicate;
    public readonly List<Action<GameObject>> HitObjectListeners = new();
    public CwWeaponBase LocalActiveWeapon;
    public bool MenuIsOpen;
    /// <summary>The slot open in the customization menu.</summary>
    public CwAttachmentSlot? MenuFocus;
    /// <summary>What the player did to the gun in the menu: slid it (in screen widths and heights), turned it (yaw and pitch in degrees), and wheel steps closer.</summary>
    public Vector2 MenuPan;
    public Vector2 MenuTurn;
    public float MenuWheel;
    public CwWeaponBase MenuTargetWeapon;
    public readonly List<Action<bool>> HitmarkerListeners = new();
    // The local player's flash: fully white until FlashWhiteUntil, then fading until FlashUntil over the picture of what they last saw
    public float FlashStart;
    public float FlashWhiteUntil;
    public float FlashUntil;
    public Texture FlashPicture;
    public SoundHandle FlashRinging;
    public Sandbox.Audio.LowPassProcessor FlashMuffle;
    // The local player's ears after an explosion. Uses the flash's ringing and muffle, so the two never stack.
    public PlayerController BlastPlayer;
    public float BlastStart;
    public float BlastUntil;
    public float BlastStrength;

    public void RaiseHitmarker( bool isHeadshot )
    {
        for ( int i = HitmarkerListeners.Count - 1; i >= 0; i-- )
            HitmarkerListeners[i]?.Invoke( isHeadshot );
    }

    /// <summary>Host: SCW itself is dealing the damage of the moment. See CwSpawnGate.</summary>
    public bool Dealing;

    /// <summary>Host: every SCW weapon deals its damage through this. Damage in an SCW weapon's name from anywhere else is refused.</summary>
    public void Deal( Component.IDamageable target, DamageInfo info )
    {
        Dealing = true;
        try { target.OnDamage( info ); }
        finally { Dealing = false; }
    }

    /// <summary>Host: something was hit by a bullet or a blade.</summary>
    public void RaiseHitObject( GameObject hit )
    {
        for ( int i = HitObjectListeners.Count - 1; i >= 0; i-- )
            HitObjectListeners[i]?.Invoke( hit );
    }
}
