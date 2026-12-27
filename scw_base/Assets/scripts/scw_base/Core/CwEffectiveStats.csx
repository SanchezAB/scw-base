/// <summary>
/// Merged runtime stats for a weapon after applying its config and every currently equipped attachment.
/// <see cref="CwWeaponBase.ComputeEffectiveStats"/> gives those of a gun in the game.
/// </summary>
public sealed class CwEffectiveStats
{
    public float Damage;
    public float HeadshotMult;
    public float Rpm;
    public float SpreadHip;
    public float SpreadAim;
    public float SpreadPerShot;
    public float MaxSpreadInc;
    public float RecoilPitch;
    public float RecoilYaw;
    /// <summary>How fast the gun comes up to the sights and down again. 2 takes half the time.</summary>
    public float AimSpeed = 1f;
    /// <summary>The server's recoil rule, which RecoilPitch and RecoilYaw already include.</summary>
    public float RecoilRule = 1f;
    public float ReloadTac;
    public float ReloadEmpty;
    public int MagSize;
    public float AdsFov;
    public Vector3 AimPosOffset;
    public Angles AimAngOffset;
    public bool IsSuppressed;
    public bool HasLaser;
    public float Magnification;
    public float SwayMult;
    public float DrawSpeed = 1f;
    public float ReloadSpeed = 1f;
    public float MouseSens = 1f;
    public float MoveSpread = 1f;
    public float SpeedDec;
    public float BobMult;
    /// <summary>Metres per second.</summary>
    public float MuzzleVelocity;
    /// <summary>Centimetres of concrete a shot can go through.</summary>
    public float Penetration;
    public int Pellets;
    public float PelletSpread;
    public bool IsSlug;

    public string FireSound;
    public string SuppressedFireSound;

    /// <summary>Seconds between two shots.</summary>
    public float ShotSeconds => 60f / MathF.Max( 1f, Rpm );

    public static CwEffectiveStats From( CwWeaponConfig cfg, IEnumerable<string> attachments )
    {
        var ammo = CwRegistry.GetAmmo( cfg.AmmoType );
        var s = new CwEffectiveStats
        {
            Damage = cfg.Damage,
            HeadshotMult = cfg.HeadshotMultiplier,
            Rpm = cfg.FireRateRpm,
            // Shotguns keep theirs: for them it is the size of the pattern
            SpreadHip = cfg.HipSpreadDegrees * (cfg.Pellets > 1 ? 1f : 1.4f),
            SpreadAim = cfg.AimSpreadDegrees * (cfg.Pellets > 1 ? 1f : 1.4f),
            SpreadPerShot = cfg.SpreadPerShot * 0.3f,
            // Below what the configs say, so people still hit something in a spray
            MaxSpreadInc = cfg.MaxSpreadInc * 0.4f,
            RecoilPitch = cfg.RecoilPitch,
            RecoilYaw = cfg.RecoilYaw,
            ReloadTac = cfg.ReloadTimeTactical,
            ReloadEmpty = cfg.ReloadTimeEmpty,
            MagSize = cfg.MagazineSize,
            AdsFov = cfg.AdsFov,
            Magnification = 1f,
            SpeedDec = cfg.SpeedDec,
            DrawSpeed = cfg.DrawSpeed,
            SwayMult = cfg.SwayIntensity,
            BobMult = cfg.BobIntensity,
            MuzzleVelocity = cfg.MuzzleVelocity > 0f ? cfg.MuzzleVelocity : ammo?.MuzzleVelocity ?? 800f,
            Penetration = ammo?.Penetration ?? 3.5f,
            Pellets = cfg.Pellets,
            PelletSpread = cfg.PelletSpreadDegrees,
            FireSound = cfg.FireSound,
            SuppressedFireSound = cfg.SuppressedFireSound,
        };

        bool builtInSuppressor = cfg.IsSuppressed;
        foreach ( var id in attachments )
        {
            var att = CwRegistry.GetAttachment( id );
            if ( att == null ) continue;

            s.Damage *= att.DamageMultiplier;
            s.SpreadHip *= att.SpreadMultiplier * att.HipSpreadMultiplier;
            s.SpreadAim *= att.SpreadMultiplier * att.AimSpreadMultiplier;
            s.SpreadPerShot *= att.SpreadPerShotMultiplier;
            s.MaxSpreadInc *= att.MaxSpreadMultiplier;
            s.MoveSpread *= att.MoveSpreadMultiplier;
            s.DrawSpeed *= att.DrawSpeedMultiplier;
            s.ReloadSpeed *= att.ReloadSpeedMultiplier;
            s.MouseSens *= att.MouseSensMultiplier;
            s.SpeedDec += att.SpeedDec;
            s.RecoilPitch *= att.RecoilMultiplier;
            s.RecoilYaw *= att.RecoilMultiplier;
            s.Rpm *= att.FireRateMultiplier;
            s.MagSize += att.MagSizeBonus;
            s.MuzzleVelocity *= att.VelocityMultiplier;
            s.Penetration *= att.PenetrationMultiplier;
            s.PelletSpread *= att.PelletSpreadMultiplier;
            if ( att.PelletsOverride > 0 ) s.Pellets = att.PelletsOverride;
            s.AimPosOffset += att.AimPosOffset;
            s.AimAngOffset += att.AimAngOffset;
            s.SwayMult *= att.SwayMultiplier;
            if ( att.AdsFovOverride > 0f ) s.AdsFov = att.AdsFovOverride;
            if ( att.IsSuppressed ) s.IsSuppressed = true;
            if ( !string.IsNullOrEmpty( att.FireSound ) ) s.FireSound = att.FireSound;
            if ( !string.IsNullOrEmpty( att.SuppressedFireSound ) ) s.SuppressedFireSound = att.SuppressedFireSound;
            if ( att.RemovesSuppressor ) builtInSuppressor = false;
            if ( att.HasLaser ) s.HasLaser = true;
            if ( att.IsSlug ) s.IsSlug = true;
            s.Magnification = MathF.Max( s.Magnification, att.Magnification );
        }

        // The maximum comes near the end of the magazine, so a burst opens up gradually
        // shortcut: over 40 rounds counts as 40, give the config its own number if a belt-fed gun needs a slower climb
        if ( cfg.SpreadPerShot > 0f )
            s.SpreadPerShot *= MathF.Min( 1f, cfg.MaxSpreadInc * 0.4f / (0.85f * Math.Clamp( s.MagSize, 1, 40 )) / (cfg.SpreadPerShot * 0.3f) );

        // After the loop, so the order of the attachments does not matter
        if ( builtInSuppressor ) s.IsSuppressed = true;

        s.ReloadTac /= s.ReloadSpeed;
        s.ReloadEmpty /= s.ReloadSpeed;

        CwServerRules.Apply( s, cfg );
        return s;
    }
}
