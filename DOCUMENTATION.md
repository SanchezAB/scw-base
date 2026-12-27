# SCW Base: documentation for modders

SCW Base is a weapon base for s&box Sandbox. It has no weapons of its own. You write one script with settings, one prefab and one spawn list, and bring your models and sounds. Aiming, recoil, spread, bullets, reloads, attachments, optics, ammo boxes, menus, NPC use and multiplayer come from the base.

This guide assumes you can write C# and know your way around the s&box editor. Code blocks that start with a file name, such as `// MyRifle.csx`, are complete files. They borrow models and sounds from the CW 2.0 Weapons addon so that you can run them before you have your own; their paths start with `cw2/`.

## Contents

1. [Getting started](#1-getting-started)
   - [What you need](#what-you-need)
   - [Folders and names](#folders-and-names)
   - [Project settings](#project-settings)
   - [How the pieces fit together](#how-the-pieces-fit-together)
2. [The example pistol, step by step](#2-the-example-pistol-step-by-step)
   - [Run it](#run-it)
   - [The script](#the-script)
   - [The prefab](#the-prefab)
   - [The spawn list](#the-spawn-list)
   - [What happens in the game](#what-happens-in-the-game)
   - [Make it yours](#make-it-yours)
   - [Give it more: sounds, slide, casings, red dot, suppressor](#give-it-more-sounds-slide-casings-red-dot-suppressor)
3. [Models and prefabs](#3-models-and-prefabs)
   - [What each model needs](#what-each-model-needs)
   - [The three prefabs](#the-three-prefabs)
   - [Which prefab numbers count](#which-prefab-numbers-count)
4. [Finding positions](#4-finding-positions)
   - [Axes](#axes)
   - [BodyBone and GunFrame](#bodybone-and-gunframe)
   - [Muzzle, ejection port and mounts](#muzzle-ejection-port-and-mounts)
   - [Aim poses](#aim-poses)
   - [Tune while playing](#tune-while-playing)
5. [Weapon examples](#5-weapon-examples)
   - [Rifle](#rifle)
   - [Shotgun](#shotgun)
   - [Grenade](#grenade)
   - [Melee weapon](#melee-weapon)
6. [Attachments](#6-attachments)
   - [How attachments work](#how-attachments-work)
   - [Slots](#slots)
   - [Where a part sits](#where-a-part-sits)
   - [Red dot](#red-dot)
   - [Scope](#scope)
   - [Suppressor and barrel sounds](#suppressor-and-barrel-sounds)
   - [Magazine and other bodygroups](#magazine-and-other-bodygroups)
   - [Foregrip](#foregrip)
   - [Bipod](#bipod)
   - [Laser](#laser)
   - [Special ammunition](#special-ammunition)
   - [Grenade launcher](#grenade-launcher)
   - [Conflicts and Requires](#conflicts-and-requires)
   - [Dropping an attachment in the world](#dropping-an-attachment-in-the-world)
7. [Ammunition and bullets](#7-ammunition-and-bullets)
   - [Built-in cartridges](#built-in-cartridges)
   - [Your own cartridge and its ammo box](#your-own-cartridge-and-its-ammo-box)
   - [Range, walls and ricochets](#range-walls-and-ricochets)
8. [Sounds](#8-sounds)
   - [A .sound file that can be heard](#a-sound-file-that-can-be-heard)
   - [Sounds in an animation](#sounds-in-an-animation)
   - [Sounds that come with the base](#sounds-that-come-with-the-base)
9. [Changing another addon's guns](#9-changing-another-addons-guns)
10. [For game makers](#10-for-game-makers)
    - [Hooks](#hooks)
    - [Attachment locks: levels and shops](#attachment-locks-levels-and-shops)
    - [Server rules](#server-rules)
    - [NPC guns](#npc-guns)
    - [Player preferences and keys](#player-preferences-and-keys)
    - [Save files](#save-files)
11. [Own code in a weapon](#11-own-code-in-a-weapon)
    - [Useful members](#useful-members)
    - [Multiplayer rules](#multiplayer-rules)
    - [What scripts cannot do](#what-scripts-cannot-do)
12. [Reference](#12-reference)
    - [CwWeaponConfig](#cwweaponconfig)
    - [CwAttachmentConfig](#cwattachmentconfig)
    - [CwAmmoConfig](#cwammoconfig)
    - [Smaller types](#smaller-types)
    - [CwPosedWeapon](#cwposedweapon)
    - [CwRegistry](#cwregistry)
    - [Hidden rules](#hidden-rules)
13. [Publishing](#13-publishing)
14. [When something does not work](#14-when-something-does-not-work)

---

## 1. Getting started

### What you need

- The s&box editor.
- SCW Base, from the Workshop or from this repository.
- For the examples: CW 2.0 Weapons, because they use its models and sounds. Your own finished addon does not need it.

### Folders and names

Create a new addon project for Sandbox and pick a folder name that nobody else uses. This guide uses `mypack`.

| What | Where |
| --- | --- |
| Scripts | `Assets/scripts/mypack/` |
| Weapon prefabs and spawn lists | `Assets/weapons/` |
| Models, sounds, pictures, other prefabs | `Assets/mypack/` |

Three kinds of names are shared by every addon a player has enabled, so start all of them with your pack's name:

- **File paths.** If two addons have a file at the same path, only one of them loads. This includes `Assets/weapons/`, where every pack puts its prefabs.
- **Class names.** The game compiles the scripts of all addons together.
- **Ids** of weapons, attachments and cartridges. They ignore upper and lower case.

### Project settings

Scripts, stylesheets and pictures that only a script names are not uploaded by themselves. List them under Resources, which is this line in the `.sbproj` file:

```json
"Resources": "scripts/**/*.csx\nmypack/ui/*.png",
```

The addon's parent package has to be Sandbox: `"ParentPackage": "facepunch.sandbox"` under `Metadata`.

### How the pieces fit together

| Piece | What it is |
| --- | --- |
| `CwWeaponConfig` | All settings of one gun |
| `CwAttachmentConfig` | All settings of one attachment |
| `CwAmmoConfig` | One cartridge |
| `CwRegistry` | The list of everything above. You add yours when your addon loads |
| `CwPosedWeapon` | The component to extend, one class per gun. It gives the config and the aim poses |
| Weapon prefab | What the player holds: your component, plus the first-person and world model prefabs |
| `.spawn` file | Allows Sandbox to spawn the prefab |

The Q menu tab of SCW lists every prefab in `Assets/weapons/` that has one of these components. You do not register anything with the menu.

---

## 2. The example pistol, step by step

`scw_example/` is a complete addon with one pistol and one attachment. It is only three files, and every gun you make has the same three:

| File | Job |
| --- | --- |
| `Assets/scripts/scw_example/ExamplePistol.csx` | Settings, attachment, aim pose |
| `Assets/weapons/example_pistol.prefab` | The object that gets spawned and held |
| `Assets/weapons/scw_example.spawn` | Permission to spawn it |

### Run it

1. Enable SCW Base and CW 2.0 Weapons. The pistol borrows the M1911 model and sounds of CW 2.0 Weapons.
2. Open `scw_example.sbproj` in the editor and press Play in a Sandbox scene.
3. Hold Q and open the SCW tab. "Example Weapons" is the pistol's own sub-tab.
4. Spawn it, pick it up, press T and put the Big Magazine on.

### The script

The two lines at the top are not inside any class. They run once when the addon loads, on the host and on every player:

```csharp
CwRegistry.RegisterWeapon( ExamplePistol.WeaponConfig );
CwRegistry.RegisterAttachment( ExamplePistol.BigMag );
```

Then the class. It extends `CwPosedWeapon`, and `sealed` is fine because nothing extends it further:

```csharp
[Title( "Example Pistol" )]
public sealed class ExamplePistol : CwPosedWeapon
```

**The attachment.** One config object. `Slot` decides which row of the T menu it is in and what it replaces. `MagSizeBonus` is added to the gun's magazine. It has no `ModelPath` and no `BodyGroups`, so nothing on the gun changes shape.

```csharp
public static readonly CwAttachmentConfig BigMag = new()
{
    Id = "example_big_mag",
    Pack = "Example",
    DisplayName = "Big Magazine",
    Slot = CwAttachmentSlot.Magazine,
    MagSizeBonus = 5,
};
```

**The weapon.** The settings come in five groups.

*Who it is.*

```csharp
Id = "example_pistol",
Pack = "Example",
DisplayName = "Example Pistol",
Category = "Pistol",
Slot = 2,
AmmoType = "45acp",
```

- `Id` is what everything else refers to: the prefab's `ConfigId`, saved presets, other addons.
- `Pack` is the name of the sub-tabs in the Q menu. Without it the gun is only under "All".
- `Category` is the line under the name in the T menu. Write what you like, except "Melee", which [has a meaning](#hidden-rules).
- `Slot` is the number key. **2 also makes it a pistol**: it is aimed close to the body and the arms swing while it is lowered.
- `AmmoType` is a [cartridge](#built-in-cartridges). It decides bullet speed, range, penetration, the empty case, and which ammo box fills the gun.

*Its models.*

```csharp
WorldModelPath = "cw2/models/weapons/m1911/m1911_w.vmdl",
BodyBone = "body",
GunFrame = new Angles( 0f, 0f, -90f ),
BarrelMountPos = new Vector3( 5f, 0f, 1.44f ),
```

- The model you *see* in first person is not here: it is the one in the [first-person prefab](#the-three-prefabs). `WorldModelPath` is for the menu, which measures the gun with it, and for thrown grenades, which look like it.
- `BodyBone` is the bone of the gun's frame. Everything on the gun is measured from it.
- `GunFrame` turns that bone's axes so that +X is forward, +Y left and +Z up. This model's bone is rolled by 90 degrees.
- `BarrelMountPos` is the end of the barrel in those axes. Tracers and the muzzle flash start there.

*Its animations*, by the names they have in the first-person model:

```csharp
AnimIdle = "idle1",
AnimFire = "shoot1",
AnimReload = "reload",
AnimReloadEmpty = "reload",
AnimDraw = "draw",
HipFireAnimation = true,
```

`HipFireAnimation` plays `AnimFire` when shooting from the hip. Without it the base only pushes the whole gun, which suits rifles.

*Its sounds.* The base plays `MagOutSound` 16% into the reload and `MagInSound` at 54%.

```csharp
FireSound = "cw2/sounds/weapons/cw_m1911/fire.sound",
MagOutSound = "cw2/sounds/weapons/cw_m1911/magout.sound",
MagInSound = "cw2/sounds/weapons/cw_m1911/magin.sound",
```

*How it shoots.*

```csharp
Damage = 24f,
FireRateRpm = 400f,
FireModes = new() { CwFireMode.Semi },
MagazineSize = 7,
StartingReserveAmmo = 42,
ReloadTimeTactical = 1.9f,
ReloadTimeEmpty = 2.3f,

AllowedAttachmentIds = new() { "example_big_mag" },
```

The gun holds 7 + 1 rounds, because `Chamberable` is on unless you turn it off. "Tactical" is a reload with a round left. A reload never ends before its animation does, so a time shorter than the animation has no effect. An attachment only fits a gun that lists its id.

**The aim pose.** Where the gun has to be so that its sights are in the middle of the screen. "irons" is required. [Finding positions](#4-finding-positions) shows how to get the numbers.

```csharp
static readonly Dictionary<string, CwAttachmentMount> Aim = new()
{
    ["irons"] = new() { LocalPos = new Vector3( 7.998f, 2.007f, 0.346f ), LocalAng = new Angles( -0.381f, 0f, 0f ) },
};
```

**Handing it to the base.** Two overrides connect the class with the data:

```csharp
protected override CwWeaponConfig DefaultConfig => WeaponConfig;
protected override Dictionary<string, CwAttachmentMount> AimPoses => Aim;
```

### The prefab

`example_pistol.prefab` has this shape. It is easiest to copy it and change the marked parts in the editor.

```text
example_pistol
│  ExamplePistol            <- your component
│  ModelCollider            <- the world model, for a gun lying around
│  Rigidbody
├─ standalone_wm            <- the visible gun while nobody holds it
│  │  BaseWeaponModel, SkinnedModelRenderer
│  ├─ muzzle
│  └─ eject
└─ Thumbnail Camera
```

On your component:

| Property | Value in the example | Meaning |
| --- | --- | --- |
| `ConfigId` | `example_pistol` | The config's `Id`. Left empty, the base fills in your `DefaultConfig`'s |
| `DisplayName` | Example Pistol | Name in the Q menu and the hotbar |
| `DisplayIcon` | `cw2/ui/m1911_icon.png` | Hotbar picture |
| `ViewModelPrefab` | `cw2/weapons/m1911_vm.prefab` | First person |
| `WorldModelPrefab` | `cw2/weapons/m1911_wm.prefab` | In the player's hands, seen by others |
| `DroppedGameObject` | the `standalone_wm` child | Shown while nobody holds it |
| `HoldType` | `pistol` | How the body holds it: `pistol`, `rifle`, `holditem`, `melee` |
| `HoldBone` | `hold_r` | Bone it hangs on |
| `UsableByNpcs` | on | Offers it in the [NPC gun list](#npc-guns) |

Most other numbers on the component belong to Sandbox's own weapons, and [the base ignores them](#which-prefab-numbers-count). That is why this prefab can say `"Damage": 16` while the pistol does 24.

### The spawn list

```json
{
  "Title": "SCW Example",
  "HideInSidebar": true,
  "Items": [
    {
      "Kind": "Item",
      "Prefab": "weapons/example_pistol.prefab"
    }
  ],
  "__references": [],
  "__version": 0
}
```

Sandbox only spawns a prefab that some `.spawn` list names. `HideInSidebar` keeps the list out of Sandbox's own menu, since the gun is already in the SCW tab. One list can hold your whole pack.

### What happens in the game

1. The addon loads, and the lines at the top of the script register the configs.
2. Someone spawns the prefab. The component looks up its `ConfigId` in the registry. This is also when the console [warns about mistakes](#14-when-something-does-not-work), such as an unknown cartridge.
3. The gun gets a full magazine, a round in the chamber and its spare rounds, times the server's rule for spare ammo.
4. The player draws it. The base makes the first-person model, plays `AnimDraw` and puts the attachments on.
5. Each shot runs on the shooter's machine at once. The host counts the round, checks the shot and deals the damage.

### Make it yours

1. Copy the three files into your addon, in the folders from [Folders and names](#folders-and-names).
2. Rename every "example": the class, both ids, the pack, the file names and the prefab path in the spawn list.
3. Open the prefab and replace the component with your class, or change its `"__type"` in a text editor. Set `ConfigId` to your new id.
4. Play and check that it still works. Only then swap in your own models and sounds, one at a time.

### Give it more: sounds, slide, casings, red dot, suppressor

The example stays small on purpose. This is the same pistol with everything a finished one has. Save it as a new script, copy `example_pistol.prefab` to `weapons/mypack_pistol.prefab` with the component `MyPistol` and the `ConfigId` `mypack_pistol`, and add that path to a spawn list.

```csharp
// MyPistol.csx
CwRegistry.RegisterWeapon( MyPistol.WeaponConfig );
CwRegistry.RegisterAttachment( MyPistol.RedDot );
CwRegistry.RegisterAttachment( MyPistol.Suppressor );
CwRegistry.RegisterAttachment( MyPistol.HotRounds );

[Title( "My Pistol" )]
public sealed class MyPistol : CwPosedWeapon
{
    public static readonly CwAttachmentConfig RedDot = new()
    {
        Id = "mypack_pistol_dot",
        Pack = "My Pack",
        DisplayName = "Pistol Red Dot",
        Slot = CwAttachmentSlot.Optic,
        AimSpreadMultiplier = 0.86f,
        AdsFovOverride = 68f,

        ReticleTexture = "cw2/materials/cw2/reticles/reticle_dot.png",
        LensPos = new Vector3( 5.54f, 0.38f, 6.47f ),
        LensSize = new Vector2( 0.96f, 0.55f ),
        ModelPath = "cw2/models/attachments/md_rmr/md_rmr.vmdl",
    };

    public static readonly CwAttachmentConfig Suppressor = new()
    {
        Id = "mypack_pistol_suppressor",
        Pack = "My Pack",
        DisplayName = "Pistol Suppressor",
        Slot = CwAttachmentSlot.Barrel,
        IsSuppressed = true,
        RecoilMultiplier = 0.85f,
        DrawSpeedMultiplier = 0.93f,
        ModelPath = "cw2/models/attachments/md_cobram2/md_cobram2.vmdl",
    };

    public static readonly CwAttachmentConfig HotRounds = new()
    {
        Id = "mypack_hot_rounds",
        Pack = "My Pack",
        DisplayName = "Hot Rounds",
        Slot = CwAttachmentSlot.Ammo,
        DamageMultiplier = 1.15f,
        VelocityMultiplier = 1.1f,
        RecoilMultiplier = 1.15f,
    };

    public static readonly CwWeaponConfig WeaponConfig = new()
    {
        Id = "mypack_pistol",
        Pack = "My Pack",
        DisplayName = "My Pistol",
        Category = "Pistol",
        Slot = 2,
        AmmoType = "45acp",
        // Units per second off the holder's speed
        SpeedDec = 7f,

        WorldModelPath = "cw2/models/weapons/m1911/m1911_w.vmdl",
        BodyBone = "body",
        GunFrame = new Angles( 0f, 0f, -90f ),
        BarrelMountPos = new Vector3( 5f, 0f, 1.44f ),

        AnimIdle = "idle1",
        AnimFire = "shoot1",
        // One of these is picked for each shot
        AnimFireVariants = new() { "shoot1", "shoot2" },
        AnimReload = "reload",
        AnimReloadEmpty = "reload",
        AnimDraw = "draw",
        ReloadSpeed = 1.25f,
        DrawSpeed = 1.5f,
        HipFireAnimation = true,
        AimKick = false,

        // The slide jumps back with each shot and stays back when the gun is empty
        BoltBone = "slide",
        BoltOffset = new Vector3( 1.392f, 0f, 0f ),
        BoltReturnSpeed = 17f,
        BoltHoldsOpen = true,

        // Throws out an empty case with each shot
        EjectPos = new Vector3( 0.1f, -0.3f, 1.85f ),

        FireSound = "cw2/sounds/weapons/cw_m1911/fire.sound",
        SuppressedFireSound = "cw2/sounds/weapons/cw_m1911/fire_suppressed.sound",
        // Replaces MagOutSound, MagInSound, BoltSound and DrawSound for these two animations
        AnimSounds = new()
        {
            ["draw"] = new()
            {
                new() { Time = 0.3f, Sound = "scw/sounds/foley_light1.sound" },
            },
            ["reload"] = new()
            {
                new() { Time = 0.51f, Sound = "cw2/sounds/weapons/cw_m1911/magout.sound" },
                new() { Time = 1.18f, Sound = "cw2/sounds/weapons/cw_m1911/magin.sound" },
                new() { Time = 1.62f, Sound = "cw2/sounds/weapons/cw_m1911/sliderelease.sound" },
            },
        },

        Damage = 25f,
        FireRateRpm = 545f,
        FireModes = new() { CwFireMode.Semi },
        MagazineSize = 7,
        StartingReserveAmmo = 56,
        ReloadTimeTactical = 1.48f,
        ReloadTimeEmpty = 1.86f,

        HipSpreadDegrees = 1.6f,
        AimSpreadDegrees = 0.28f,
        RecoilPitch = 0.95f,
        RecoilYaw = 0.35f,
        // 90 is no zoom at all
        AdsFov = 84f,

        // Lower and closer while sprinting. The default pose is a rifle's.
        SprintPos = new Vector3( 0f, 0.5f, -0.7f ),
        SprintAng = new Angles( 9f, 12f, -6f ),

        AllowedAttachmentIds = new() { "mypack_pistol_dot", "mypack_pistol_suppressor", "mypack_hot_rounds" },
        AttachmentMounts = new()
        {
            ["mypack_pistol_dot"] = new() { LocalPos = new Vector3( -0.464f, -0.216f, -1.592f ), Scale = 0.6f },
            ["mypack_pistol_suppressor"] = new() { LocalPos = new Vector3( 7.498f, -0.002f, 1.479f ), LocalAng = new Angles( 0f, 180f, -90f ), Scale = 0.75f },
        },
    };

    // One pose per sight. The key is the optic's id.
    static readonly Dictionary<string, CwAttachmentMount> Aim = new()
    {
        ["irons"] = new() { LocalPos = new Vector3( 7.998f, 2.007f, 0.346f ), LocalAng = new Angles( -0.381f, 0f, 0f ) },
        ["mypack_pistol_dot"] = new() { LocalPos = new Vector3( -3.22f, 2.004f, 0.062f ) },
    };

    // This world model has no bone called "body", so say where that bone would be, and how much bigger the model is
    static readonly CwAttachmentMount WorldFrame = new() { LocalPos = new Vector3( 4.52f, 0.62f, 1.61f ), Scale = 1.523f };

    protected override CwWeaponConfig DefaultConfig => WeaponConfig;
    protected override Dictionary<string, CwAttachmentMount> AimPoses => Aim;
    protected override CwAttachmentMount WorldBodyFrame => WorldFrame;
}
```

---

## 3. Models and prefabs

### What each model needs

**First-person model.** The gun and both arms in one model, with the animations in it.

- Sequences for idle, firing, reload and draw. A shotgun that loads shell by shell needs three for the reload, a grenade needs one for the pin.
- A bone for the gun's frame (`BodyBone`), and one for the slide or bolt if you want it to move by itself (`BoltBone`).
- Bodygroups for every part you want to swap or hide: stocks, barrels, rails, folding sights, magazines. Choice 0 has to be the stock look.
- The material attribute `arms` on the arms' materials. The T menu hides them with it, because it shows the gun from further away.

**World model.** The gun alone, with the same bodygroup names. If it has the same body bone, attachments find their place by themselves. If not, override `WorldBodyFrame`, as the pistol above does.

**Attachment model.** The part alone. Any origin works, since you place it per gun.

### The three prefabs

**First-person prefab** (`ViewModelPrefab`), for example `mypack/weapons/pistol_vm.prefab`:

```text
pistol_vm              ViewModel component; its Renderer, MuzzleGameObject and ShellEjectGameObject point at the objects below
└─ Viewmodel           SkinnedModelRenderer, rotation yaw -90
   ├─ muzzle
   └─ eject
```

On the `SkinnedModelRenderer`:

| Property | Value | Why |
| --- | --- | --- |
| `Model` | your first-person model | |
| `UseAnimGraph` | off | The base plays sequences by name |
| `CreateBoneObjects` | on | Attachments hang on bones |
| `BodyGroups` | all on | The base then sets each group to its own choice |
| `RenderOptions` | Overlay on, Game off | The gun is drawn over the world |
| Shadows (`RenderType`) | off | |

The base turns this object while you play, so the yaw of -90 is for looking at it in the editor. It expects a model whose barrel points along its own +Y, as Source 1 guns do. If yours points along +X, turn it by 90 degrees in its `.vmdl`.

**World prefab** (`WorldModelPrefab`): a `BaseWeaponModel` component on the root and a child with the `SkinnedModelRenderer` of the world model, `CreateBoneObjects` on. Move and turn that child until the gun lies in the hand. Add a `muzzle` object at the end of the barrel, set as `MuzzleGameObject`.

**Weapon prefab** in `Assets/weapons/`: see [the example's](#the-prefab).

A brand-new prefab file can spawn empty until you restart the editor once.

### Which prefab numbers count

Your component inherits from Sandbox's weapons, so the inspector shows many properties. The config wins for everything that is about shooting.

| Used from the prefab | Ignored, or overwritten by the base |
| --- | --- |
| `ConfigId`, `DisplayName`, `DisplayIcon` | `Ballistics` with its damage, pellets, range and spread |
| `ViewModelPrefab`, `WorldModelPrefab`, `DroppedGameObject` | `ClipMaxSize`, `StartingAmmo`, `UsesAmmo`, `PrimaryAmmoType` |
| `HoldType`, `HoldBone`, `Handedness` | `PrimaryDelay`, `ReloadTime`, `PrimaryAutomatic` |
| `UsableByNpcs` and the `Npc` block (range, bursts, rests, aim) | `AttackSound`, `DryFireSound`, `RecoilPitch`, `RecoilYaw` |
| | `AimFovScale`, `AimFovTransitionTime`, `PreferredSlot` |

---

## 4. Finding positions

### Axes

All positions in the configs are in units (inches) with **+X forward, +Y left, +Z up**. The two exceptions are a mount with a `BoneName`, which uses that bone's own axes, and `CwLauncherHold.ArmOffset`, which uses the view model's (+Y forward).

### BodyBone and GunFrame

1. Open the first-person model in ModelDoc and show its bones. The body bone is the one that moves with the gun's frame in every animation, not with the slide, the magazine or a hand.
2. Look at its axes in the idle animation and find the turn that makes +X point out of the barrel, +Y left and +Z up. It is nearly always a mix of 90 and 180 degrees:

| Bone's axes on the gun | `GunFrame` |
| --- | --- |
| Already X forward, Z up | `new Angles( 0f, 0f, 0f )` |
| X backwards, Z up | `new Angles( 0f, 180f, 0f )` |
| X forward, rolled onto its side | `new Angles( 0f, 0f, 90f )` or `-90f` |

3. Check it in the game: put on an attachment with a model and give it the mount `LocalPos = new Vector3( 10f, 0f, 0f )`. It has to move ten units towards the muzzle. If it goes sideways or down, the frame is wrong.

Get this right first. Every other number depends on it.

### Muzzle, ejection port and mounts

Measure them from the body bone, in the axes above. ModelDoc shows a bone's position, so the difference between the body bone and a point on the mesh is what you need, turned by `GunFrame`.

- `BarrelMountPos`: end of the barrel. If tracers start in the wrong place, this is it.
- `EjectPos`: the ejection port. Leave it out and no cases fly.
- `AttachmentMounts`: one per attachment. Start at the gun's rough spot for it, then use [tuning](#tune-while-playing).

### Aim poses

An aim pose is where the first-person model sits, relative to where it is with no offset, so that the sight is in the middle of the view. `LocalPos` moves it, `LocalAng` turns it.

1. Start with `LocalAng` at zero and `LocalPos` at a similar gun's values.
2. Y and Z line it up: change them until the front sight is in the middle of the screen, left to right and then up and down.
3. X is how close the gun is to the eye. Pistols ignore it.
4. Turn it in `LocalAng` by tenths of a degree until the rear sight is level with the front one, then correct Y and Z again.
5. Repeat for each optic, with the optic's id as the key. For a red dot, get the glass in the middle; the dot always shows where the gun points.

Bullets go to the middle of the screen, whatever the pose is. A wrong pose looks wrong, but does not make the gun shoot elsewhere.

### Tune while playing

Configs are `static readonly` objects, and those keep their old content until the editor restarts. For tuning, put the numbers on the component instead. This works for poses and mounts alike:

```csharp
// MyTuner.csx
// Put this component on a copy of your prefab while tuning. Change the numbers in the inspector of the held gun while you play.
[Title( "My Pistol (tuning)" )]
public sealed class MyPistolTuner : CwPosedWeapon
{
    [Property] public Vector3 AimAt { get; set; } = new Vector3( 7.998f, 2.007f, 0.346f );
    [Property] public Angles AimTurn { get; set; } = new Angles( -0.381f, 0f, 0f );

    protected override CwWeaponConfig DefaultConfig => MyPistol.WeaponConfig;

    // A new dictionary on every read, so the inspector's numbers count at once
    protected override Dictionary<string, CwAttachmentMount> AimPoses => new()
    {
        ["irons"] = new() { LocalPos = AimAt, LocalAng = AimTurn },
    };
}
```

When it fits, copy the numbers into the real script. For a mount, change the config's own entry (`MyPistol.WeaponConfig.AttachmentMounts["…"].LocalPos`) from your code and take the attachment off and on again: mounts are read when the parts are built.

---
## 5. Weapon examples

Each block is a complete script. For the prefab, copy the one in `Assets/weapons/` that the example names, put your class on it, set `ConfigId`, and add it to a [spawn list](#the-spawn-list).

### Rifle

Prefab to copy: `weapons/ak74.prefab` of CW 2.0 Weapons. This one shows a longer attachment list: a scope, a suppressor, a magazine that changes shape, a foregrip with a hand pose, a barrel with its own sound and iron sights, a laser that needs a rail, and a conflict. [Attachments](#6-attachments) explains each part.

```csharp
// MyRifle.csx
CwRegistry.RegisterWeapon( MyRifle.WeaponConfig );
CwRegistry.RegisterAttachment( MyRifleParts.RedDot );
CwRegistry.RegisterAttachment( MyRifleParts.Scope );
CwRegistry.RegisterAttachment( MyRifleParts.Suppressor );
CwRegistry.RegisterAttachment( MyRifleParts.LongMag );
CwRegistry.RegisterAttachment( MyRifleParts.Grip );
CwRegistry.RegisterAttachment( MyRifleParts.HeavyBarrel );
CwRegistry.RegisterAttachment( MyRifleParts.Laser );

public static class MyRifleParts
{
    public static readonly CwAttachmentConfig RedDot = new()
    {
        Id = "mypack_rifle_dot",
        Pack = "My Pack",
        DisplayName = "Rifle Red Dot",
        Slot = CwAttachmentSlot.Optic,
        AimSpreadMultiplier = 0.86f,
        AdsFovOverride = 60f,
        HidesIronSights = true,
        ReticleTexture = "cw2/materials/cw2/reticles/reticle_dot.png",
        LensPos = new Vector3( 6.5f, 0.24f, 6.76f ),
        LensSize = new Vector2( 1.02f, 1.02f ),
        ModelPath = "cw2/models/attachments/md_aimpoint/md_aimpoint.vmdl",
    };

    public static readonly CwAttachmentConfig Scope = new()
    {
        Id = "mypack_scope",
        Pack = "My Pack",
        DisplayName = "4x Scope",
        Slot = CwAttachmentSlot.Optic,
        AimSpreadMultiplier = 0.72f,
        HipSpreadMultiplier = 1.22f,
        DrawSpeedMultiplier = 0.93f,
        SpeedDec = 2f,
        AdsFovOverride = 64f,
        ReticleTexture = "cw2/materials/cw2/reticles/scope_pso.png",
        Magnification = 4f,
        LensPos = new Vector3( 0.837f, -0.156f, 5.306f ),
        LensSize = new Vector2( 1.41f, 1.39f ),
        LensUv = new Vector4( 0f, -1f, 1f, 0f ),
        ModelPath = "cw2/models/attachments/md_pso1/md_pso1.vmdl",
    };

    public static readonly CwAttachmentConfig Suppressor = new()
    {
        Id = "mypack_rifle_suppressor",
        Pack = "My Pack",
        DisplayName = "Rifle Suppressor",
        Slot = CwAttachmentSlot.Barrel,
        IsSuppressed = true,
        RecoilMultiplier = 0.85f,
        DrawSpeedMultiplier = 0.9f,
        SpeedDec = 2f,
        ModelPath = "cw2/models/attachments/md_pbs1/md_pbs1.vmdl",
    };

    public static readonly CwAttachmentConfig LongMag = new()
    {
        Id = "mypack_long_mag",
        Pack = "My Pack",
        DisplayName = "45 Round Magazine",
        Slot = CwAttachmentSlot.Magazine,
        MagSizeBonus = 15,
        ReloadSpeedMultiplier = 0.9f,
        BodyGroups = new() { ["magazines"] = 1 },
    };

    public static readonly CwAttachmentConfig Grip = new()
    {
        Id = "mypack_grip",
        Pack = "My Pack",
        DisplayName = "Foregrip",
        Slot = CwAttachmentSlot.Underbarrel,
        IsForegrip = true,
        RecoilMultiplier = 0.875f,
        ModelPath = "cw2/models/attachments/md_foregrip/md_foregrip.vmdl",
    };

    public static readonly CwAttachmentConfig HeavyBarrel = new()
    {
        Id = "mypack_heavy_barrel",
        Pack = "My Pack",
        DisplayName = "Heavy Barrel",
        Slot = CwAttachmentSlot.Receiver,
        DamageMultiplier = 1.1f,
        SpreadMultiplier = 0.8f,
        SpeedDec = 3f,
        BodyGroups = new() { ["barrel"] = 1, ["receiver"] = 1 },
        FireSound = "cw2/sounds/weapons/cw_ak74/rpk_fire.sound",
        SuppressedFireSound = "cw2/sounds/weapons/cw_ak74/rpk_fire_suppressed.sound",
        // The bipod is part of the barrel's mesh, so say where its feet are, seen from the muzzle
        IsBipod = true,
        BipodFeet = new Vector3( 4.4f, 0f, -12.8f ),
    };

    public static readonly CwAttachmentConfig Laser = new()
    {
        Id = "mypack_laser",
        Pack = "My Pack",
        DisplayName = "Laser",
        Slot = CwAttachmentSlot.Laser,
        HasLaser = true,
        HipSpreadMultiplier = 0.76f,
        ModelPath = "cw2/models/attachments/md_anpeq15/md_anpeq15.vmdl",
    };

    public static readonly Dictionary<string, CwAttachmentMount> Mounts = new()
    {
        ["mypack_rifle_dot"] = new() { LocalPos = new Vector3( -6.6f, -0.247f, -2.79f ) },
        ["mypack_scope"] = new() { LocalPos = new Vector3( -5.521f, -0.174f, -1.107f ), LocalAng = new Angles( 0f, 180f, 0f ), Scale = 0.8f },
        ["mypack_rifle_suppressor"] = new() { LocalPos = new Vector3( 19.57f, 0f, -0.816f ), LocalAng = new Angles( 0f, 180f, 0f ) },
        // Further forward while the longer barrel is on
        ["mypack_rifle_suppressor+mypack_heavy_barrel"] = new() { LocalPos = new Vector3( 28f, 0f, -0.816f ) },
        ["mypack_grip"] = new() { LocalPos = new Vector3( -4.151f, -0.433f, -2.721f ), Scale = 0.75f },
        ["mypack_laser"] = new() { LocalPos = new Vector3( 3.55f, -0.11f, 2.75f ), LocalAng = new Angles( 0f, 180f, 0f ), Scale = 0.45f },
    };

    public static readonly Dictionary<string, CwAttachmentMount> AimPoses = new()
    {
        ["irons"] = new() { LocalPos = new Vector3( -3.816f, 2.468f, 0.894f ), LocalAng = new Angles( -0.21f, -0.401f, 0f ) },
        // Iron sights sit elsewhere with the other barrel
        ["irons+mypack_heavy_barrel"] = new() { LocalPos = new Vector3( -3.472f, 2.433f, 0.922f ), LocalAng = new Angles( -0.125f, -0.25f, 0f ) },
        ["mypack_rifle_dot"] = new() { LocalPos = new Vector3( -2.59f, 2.371f, -0.925f ) },
        ["mypack_scope"] = new() { LocalPos = new Vector3( 0.65f, 2.5f, -0.101f ) },
    };

    // Every bone of the left arm and hand, relative to BodyBone, while it holds the grip
    public static readonly CwGripPose GripPose = new()
    {
        ReloadCycle = 0.65f,
        ReloadEmptyCycle = 0.9f,
        DrawCycle = 0.85f,
        Bones = new()
        {
            new() { BoneName = "Left_L_Arm", LocalPos = new Vector3( -1.582f, -7.018f, -8.404f ), LocalAng = new Angles( -32.916f, 124.621f, -27.816f ) },
            new() { BoneName = "Left_Hand", LocalPos = new Vector3( -5.462f, -1.397f, -3.982f ), LocalAng = new Angles( -33.511f, 163.749f, 10.406f ) },
            new() { BoneName = "Left4", LocalPos = new Vector3( -7.766f, -0.888f, -1.243f ), LocalAng = new Angles( -12.29f, 112.041f, -95.848f ) },
            new() { BoneName = "Left5", LocalPos = new Vector3( -8.21f, 0.208f, -0.985f ), LocalAng = new Angles( -8.173f, 34.13f, -80.56f ) },
            new() { BoneName = "Left6", LocalPos = new Vector3( -7.6f, 0.621f, -0.879f ), LocalAng = new Angles( 2.276f, 4.492f, -80.372f ) },
            new() { BoneName = "Left7", LocalPos = new Vector3( -8.041f, -0.95f, -1.888f ), LocalAng = new Angles( -10.847f, 85.222f, -82.258f ) },
            new() { BoneName = "Left8", LocalPos = new Vector3( -7.927f, 0.411f, -1.626f ), LocalAng = new Angles( 2.401f, 23.564f, -77.481f ) },
            new() { BoneName = "Left9", LocalPos = new Vector3( -7.097f, 0.773f, -1.664f ), LocalAng = new Angles( 7.885f, -16.623f, -80.647f ) },
            new() { BoneName = "Left10", LocalPos = new Vector3( -8.307f, -0.863f, -2.58f ), LocalAng = new Angles( -5.961f, 71.289f, -81.427f ) },
            new() { BoneName = "Left11", LocalPos = new Vector3( -7.904f, 0.327f, -2.449f ), LocalAng = new Angles( -3.846f, 27.125f, -81.185f ) },
            new() { BoneName = "Left12", LocalPos = new Vector3( -7.088f, 0.745f, -2.387f ), LocalAng = new Angles( 7.3f, -26.445f, -80.102f ) },
            new() { BoneName = "Left13", LocalPos = new Vector3( -8.579f, -0.7f, -3.231f ), LocalAng = new Angles( -13.454f, 84.449f, -69.755f ) },
            new() { BoneName = "Left14", LocalPos = new Vector3( -8.502f, 0.091f, -3.041f ), LocalAng = new Angles( 5.525f, 20.191f, -70.105f ) },
            new() { BoneName = "Left15", LocalPos = new Vector3( -7.84f, 0.335f, -3.109f ), LocalAng = new Angles( 2.409f, 16.135f, -68.066f ) },
            new() { BoneName = "Left1", LocalPos = new Vector3( -5.806f, -0.648f, -2.32f ), LocalAng = new Angles( -40.554f, 108.659f, -48.224f ) },
            new() { BoneName = "Left2", LocalPos = new Vector3( -6.127f, 0.303f, -1.461f ), LocalAng = new Angles( -5.65f, 134.066f, -73.217f ) },
            new() { BoneName = "Left3", LocalPos = new Vector3( -6.865f, 1.065f, -1.356f ), LocalAng = new Angles( 68.315f, -173.441f, -43.823f ) },
            new() { BoneName = "twist_L", LocalPos = new Vector3( -5.028f, -2.042f, -4.478f ), LocalAng = new Angles( -34.696f, 125.855f, 63.131f ) },
            new() { BoneName = "twist_L01", LocalPos = new Vector3( -5.185f, -1.815f, -4.299f ), LocalAng = new Angles( -34.716f, 125.867f, 63.124f ) },
            new() { BoneName = "Right_L_Arm01", LocalPos = new Vector3( -1.584f, -7.022f, -8.401f ), LocalAng = new Angles( 32.899f, -55.391f, -152.191f ) },
            new() { BoneName = "Right_U_Arm01", LocalPos = new Vector3( 8.051f, -9.136f, -6.443f ), LocalAng = new Angles( -4.081f, 2.784f, -51.192f ) },
        },
    };
}

[Title( "My Rifle" )]
public sealed class MyRifle : CwPosedWeapon
{
    public static readonly CwWeaponConfig WeaponConfig = new()
    {
        Id = "mypack_rifle",
        Pack = "My Pack",
        DisplayName = "My Rifle",
        Category = "Assault Rifle",
        Slot = 3,
        AmmoType = "5.45x39",
        SpeedDec = 30f,

        WorldModelPath = "cw2/models/weapons/ak74/ak74_w.vmdl",
        BodyBone = "ak74_body",
        GunFrame = new Angles( 0f, 180f, 0f ),
        BarrelMountPos = new Vector3( 18.6f, 0f, 0.3f ),
        EjectPos = new Vector3( 2.2f, -0.6f, 1f ),
        // The rail for red dots: choice 1 while an optic with HidesIronSights is on
        HideSightsBodyGroup = "rail",

        AnimIdle = "idle",
        AnimFire = "fire1",
        AnimReload = "reload",
        AnimReloadEmpty = "reload",
        AnimDraw = "draw",
        ReloadSpeed = 0.7f,

        // No HipFireAnimation: the base pushes the gun back and moves the bolt
        BoltBone = "ak74_Bolt",
        BoltOffset = new Vector3( 3.6f, 0f, 0f ),

        FireSound = "cw2/sounds/weapons/cw_ak74/fire.sound",
        SuppressedFireSound = "cw2/sounds/weapons/cw_ak74/fire_suppressed.sound",
        AnimSounds = new()
        {
            ["draw"] = new() { new() { Time = 0f, Sound = "scw/sounds/foley_medium1.sound" } },
            ["reload"] = new()
            {
                new() { Time = 0.15f, Sound = "cw2/sounds/weapons/cw_akm_official/mag_out.sound" },
                new() { Time = 1.05f, Sound = "cw2/sounds/weapons/cw_akm_official/mag_in.sound" },
                new() { Time = 1.95f, Sound = "cw2/sounds/weapons/cw_akm_official/bolt_back.sound" },
                new() { Time = 2.1f, Sound = "cw2/sounds/weapons/cw_akm_official/bolt_forward.sound" },
            },
        },

        Damage = 31f,
        HeadshotMultiplier = 2.2f,
        FireRateRpm = 650f,
        // The first one is what the gun starts in
        FireModes = new() { CwFireMode.Auto, CwFireMode.Burst, CwFireMode.Semi, CwFireMode.Safe },
        BurstCount = 3,
        MagazineSize = 30,
        StartingReserveAmmo = 120,
        ReloadTimeTactical = 2.36f,
        ReloadTimeEmpty = 3.71f,

        HipSpreadDegrees = 2.3f,
        AimSpreadDegrees = 0.26f,
        SpreadPerShot = 0.5f,
        MaxSpreadInc = 4f,
        SpreadRecoveryPerSecond = 3.5f,
        RecoilPitch = 1.25f,
        RecoilYaw = 0.55f,

        AllowedAttachmentIds = new() { "mypack_rifle_dot", "mypack_scope", "mypack_rifle_suppressor", "mypack_long_mag", "mypack_grip", "mypack_heavy_barrel", "mypack_laser" },
        AttachmentMounts = MyRifleParts.Mounts,
        // The barrel's bipod and the grip would be in the same place
        Conflicts = new() { new() { A = "mypack_heavy_barrel", B = "mypack_grip" } },
        // The laser sits on the rail, which only shows with the red dot
        Requires = new() { ["mypack_laser"] = new[] { "mypack_rifle_dot" } },
    };

    protected override CwWeaponConfig DefaultConfig => WeaponConfig;
    protected override Dictionary<string, CwAttachmentMount> AimPoses => MyRifleParts.AimPoses;
    protected override CwGripPose GripPose => MyRifleParts.GripPose;
}
```

### Shotgun

Prefab to copy: `weapons/m3super90.prefab`. What makes it a shotgun is `Pellets` above 1. Each pellet does the full `Damage`, so 12 pellets of 9 are 108 at most.

```csharp
// MyShotgun.csx
CwRegistry.RegisterWeapon( MyShotgun.WeaponConfig );

[Title( "My Shotgun" )]
public sealed class MyShotgun : CwPosedWeapon
{
    public static readonly CwWeaponConfig WeaponConfig = new()
    {
        Id = "mypack_shotgun",
        Pack = "My Pack",
        DisplayName = "My Shotgun",
        Category = "Shotgun",
        Slot = 4,
        AmmoType = "12g",
        SpeedDec = 30f,

        WorldModelPath = "cw2/models/weapons/m3super90/m3super90_w.vmdl",
        BodyBone = "Spas_Body",
        GunFrame = new Angles( 0f, 90f, 180f ),
        BarrelMountPos = new Vector3( 27.937f, -2.348f, -1.899f ),
        // The shell that is only for the reload is hidden in the T menu
        SpareMagazineBones = new() { "Spas_Shell" },

        Pellets = 12,
        PelletSpreadDegrees = 1.17f,
        Damage = 9f,
        FireRateRpm = 141f,
        MagazineSize = 8,
        StartingReserveAmmo = 32,

        // One shell at a time. Fire stops the loading after the shell in hand.
        ShellReload = true,
        AnimReloadStart = "start_reload",
        AnimInsert = "insert",
        AnimReloadEnd = "after_reload",
        ReloadStartTime = 0.3f,
        InsertShellTime = 0.5f,
        ReloadFinishTime = 1f,

        AnimIdle = "idle",
        AnimFire = "shoot1",
        AnimFireVariants = new() { "shoot1", "shoot2" },
        AnimDraw = "draw",
        // The pumping is in the firing animation, so play it always and leave out the base's own push
        HipFireAnimation = true,
        AimFireAnimation = true,
        KickPosScale = Vector3.Zero,
        KickAngScale = Angles.Zero,
        // The case comes out when the pump is pulled, not with the shot
        EjectPos = new Vector3( 9.7f, -2.35f, -2.4f ),
        EjectDelay = 0.3f,

        FireSound = "cw2/sounds/weapons/cw_m3/fire.sound",
        AnimSounds = new()
        {
            ["insert"] = new() { new() { Time = 0.1f, Sound = "cw2/sounds/weapons/cw_m3/insert.sound" } },
            ["after_reload"] = new() { new() { Time = 0.1f, Sound = "cw2/sounds/weapons/cw_m3/pump.sound" } },
            ["shoot1"] = new() { new() { Time = 0.3f, Sound = "cw2/sounds/weapons/cw_m3/pump.sound" } },
            ["shoot2"] = new() { new() { Time = 0.3f, Sound = "cw2/sounds/weapons/cw_m3/pump.sound" } },
        },

        HipSpreadDegrees = 2.25f,
        RecoilPitch = 3.15f,
        RecoilYaw = 1.26f,
    };

    static readonly Dictionary<string, CwAttachmentMount> Aim = new()
    {
        ["irons"] = new() { LocalPos = new Vector3( -3.004f, 2.599f, 1.087f ), LocalAng = new Angles( -0.026f, 0.079f, 0f ) },
    };

    protected override CwWeaponConfig DefaultConfig => WeaponConfig;
    protected override Dictionary<string, CwAttachmentMount> AimPoses => Aim;
}
```

`AnimReloadEnd` only plays when the gun was empty, because only then does the first shell have to be chambered.

### Grenade

Prefab to copy: `weapons/frag.prefab`. The player holds the button to keep the pin pulled and throws by letting go. The base throws a copy of `WorldModelPath` with real physics.

```csharp
// MyGrenade.csx
CwRegistry.RegisterWeapon( MyGrenade.WeaponConfig );

[Title( "My Grenade" )]
public sealed class MyGrenade : CwPosedWeapon
{
    public static readonly CwWeaponConfig WeaponConfig = new()
    {
        Id = "mypack_grenade",
        Pack = "My Pack",
        DisplayName = "My Grenade",
        Category = "Throwable",
        Slot = 5,
        SpeedDec = 5f,

        WorldModelPath = "cw2/models/weapons/frag/frag_w.vmdl",
        BodyBone = "Base",
        // A thing without a barrel: its middle, seen from BodyBone. The ammo tag hangs there.
        BodyCentre = new Vector3( 0f, -0.16f, -0.03f ),
        HipPos = new Vector3( 0f, -0.5f, -0.8f ),

        IsProjectile = true,
        GrenadeEffect = CwGrenadeEffect.Explode,
        ProjectileFuseSeconds = 3f,
        ProjectileRadius = 800f,
        Damage = 120f,

        // One in the hand, two more in the pocket
        MagazineSize = 1,
        Chamberable = false,
        StartingReserveAmmo = 2,
        FireRateRpm = 60f,
        ReloadTimeTactical = 0.9f,
        ReloadTimeEmpty = 0.9f,

        AnimPinPull = "pullpin",
        AnimFire = "throw",
        AnimReload = "deploy",
        AnimReloadEmpty = "deploy",
        AnimDraw = "deploy",
        DrawSound = "scw/sounds/cloth_1.sound",
        BounceSound = "scw/sounds/grenade_bounce.sound",
        AnimSounds = new() { ["pullpin"] = new() { new() { Time = 0.33f, Sound = "scw/sounds/pinpull.sound" } } },

        AdsFov = 90f,
    };

    protected override CwWeaponConfig DefaultConfig => WeaponConfig;
}
```

| `GrenadeEffect` | What it does | `ProjectileRadius` | `Damage` |
| --- | --- | --- | --- |
| `Explode` | Explosion, ringing ears | Reach of the blast | In the middle |
| `Smoke` | A cloud, 15 seconds at the default server rule | Size of the cloud | Not used |
| `Flash` | Blinds and deafens who looks at it | How far away it still blinds | Not used |

For smoke, set `ExplodeSound = "scw/sounds/smoke_pop.sound"`. A player with an `Explode` grenade can throw it with the quick grenade key while holding a gun. When the last one is gone, the weapon leaves the inventory.

### Melee weapon

The base has no melee attack, because every weapon wants its own. It gives you the holding, the draw, the menus and a safe way to deal damage. The host looks for the hit itself; the player's machine only says that it swung. Never let a client say what it hit or how much damage it did.

```csharp
// MyKnife.csx
CwRegistry.RegisterWeapon( MyKnife.WeaponConfig );

[Title( "My Knife" )]
public sealed class MyKnife : CwPosedWeapon
{
    public static readonly CwWeaponConfig WeaponConfig = new()
    {
        Id = "mypack_knife",
        Pack = "My Pack",
        DisplayName = "My Knife",
        // This word turns off everything about ammo and aiming
        Category = "Melee",
        Slot = 6,

        WorldModelPath = "cw2/models/weapons/extrema_ratio/extrema_ratio_w.vmdl",
        BodyBone = "ExtremaRatioMk21",
        BodyCentre = new Vector3( 0f, 0f, 2.64f ),

        AnimIdle = "idle1",
        AnimDraw = "draw",
        MagazineSize = 1,
        Chamberable = false,
        StartingReserveAmmo = 0,
        AdsFov = 90f,
        Damage = 40f,
    };

    protected override CwWeaponConfig DefaultConfig => WeaponConfig;

    const float SwingSeconds = 0.5f;
    const float Reach = 60f;

    float _nextSwing;
    float _hostNextSwing;
    readonly CwRateLimit _swingLimit = new();

    public override bool CanPrimaryAttack()
        => !IsBusy && !Shared.MenuIsOpen && !IsFireBlocked() && !CwBinds.TakesClick( "attack1" ) && Time.Now >= _nextSwing;

    public override void PrimaryAttack()
    {
        if ( IsProxy || !CanPrimaryAttack() ) return;
        _nextSwing = Time.Now + SwingSeconds;
        PlayViewModelAnim( "midslash1", looping: false );
        RpcSwing();
    }

    protected override void OnControl()
    {
        base.OnControl();
        // Nothing to aim with
        IsAiming = false;
    }

    [Rpc.Broadcast]
    void RpcSwing()
    {
        // Only from the holder, and not more often than a person can swing
        if ( !CalledByOwner || !_swingLimit.Allows( 4f, 4f ) ) return;
        Sound.Play( "cw2/sounds/weapons/knife/slash.sound", WorldPosition );

        if ( !Networking.IsHost || Time.Now < _hostNextSwing - 0.1f || IsFireBlocked() ) return;
        _hostNextSwing = Time.Now + SwingSeconds;
        Hit();
    }

    // Public, because scripts cannot always call a private method through a base class
    public void Hit()
    {
        var controller = Owner?.Controller;
        if ( !Networking.IsHost || controller == null ) return;

        var from = controller.EyePosition;
        var dir = controller.EyeAngles.ToRotation().Forward;
        var tr = Scene.Trace.Sphere( 5f, from, from + dir * Reach )
            .IgnoreGameObjectHierarchy( Owner.GameObject )
            .WithoutTags( "playercontroller", "trigger", "playerclip" )
            .UseHitboxes()
            .Run();
        if ( !tr.Hit || tr.GameObject == null ) return;

        Shared.RaiseHitObject( tr.GameObject );
        var target = tr.GameObject.Components.Get<IDamageable>( FindMode.EverythingInSelfAndAncestors );
        if ( target == null ) return;

        // Damage of an SCW weapon has to go through Deal, anything else is refused
        Shared.Deal( target, new DamageInfo
        {
            Damage = Config.Damage * CwServerRules.Get( CwServerRules.Knife ),
            Attacker = DamageAttacker,
            Weapon = GameObject,
            Origin = from,
            Position = tr.HitPosition,
            Hitbox = tr.Hitbox,
        } );
        RpcConfirmHit( false );
    }
}
```

Prefab to copy: `weapons/extrema_ratio.prefab`. The knife of CW 2.0 Weapons (`KnifeWeapon.csx`) goes further, with a second attack and more damage from behind.

---
## 6. Attachments

### How attachments work

An attachment is a `CwAttachmentConfig`. It works on a gun when three things are true:

1. It is registered: `CwRegistry.RegisterAttachment( … )`.
2. The gun lists its id in `AllowedAttachmentIds`.
3. If it has a model, the gun has a mount for it, and an optic also has an aim pose.

The attachment itself knows nothing about guns, so one config fits any number of them. Everything about a particular gun is in that gun's config.

**Numbers.** Fields that end in `Multiplier` are multiplied together over all attachments, and 1 changes nothing. `MagSizeBonus` and `SpeedDec` are added. The T menu works out what changes and shows it to the player, so there is no text to write.

| Field | Above 1 |
| --- | --- |
| `DamageMultiplier`, `FireRateMultiplier`, `VelocityMultiplier`, `PenetrationMultiplier` | More of it |
| `DrawSpeedMultiplier`, `ReloadSpeedMultiplier`, `MouseSensMultiplier` | Quicker |
| `RecoilMultiplier`, `SwayMultiplier` | More kick, more sway |
| `SpreadMultiplier` | Less accurate, aimed and from the hip |
| `HipSpreadMultiplier`, `AimSpreadMultiplier` | Less accurate in that case only |
| `SpreadPerShotMultiplier`, `MaxSpreadMultiplier` | Loses accuracy faster, or further, in long bursts |
| `MoveSpreadMultiplier` | Less accurate while moving |

### Slots

`Optic`, `Barrel`, `Underbarrel`, `Magazine`, `Spring`, `Stock`, `Laser`, `Ammo`, `Receiver`.

**A gun holds one attachment per slot.** Mounting a second one takes the first off. So pick the slot by what may not be combined, not by what the part is called:

- A suppressor goes in `Barrel`. A longer barrel that a suppressor screws onto goes in `Receiver`, or the player could never have both.
- `Receiver` parts also decide first where [other parts sit](#where-a-part-sits).
- `Spring` is for things inside the gun that nobody sees.

### Where a part sits

`AttachmentMounts` on the gun, by attachment id. `LocalPos` is in weapon space from `BodyBone`, `LocalAng` turns the model, `Scale` sizes it.

```csharp
AttachmentMounts = new()
{
    ["mypack_scope"] = new() { LocalPos = new Vector3( 2f, 0f, 3.1f ), Scale = 0.8f },

    // Where it is while another part is on. Only LocalPos counts here; the turn and the scale stay those of the entry above.
    ["mypack_suppressor+mypack_long_barrel"] = new() { LocalPos = new Vector3( 28f, 0f, -0.8f ) },

    // Follows another bone, such as the magazine's. Position and turn are then in that bone's own axes.
    ["mypack_mag_coupler"] = new() { BoneName = "magazine", LocalPos = new Vector3( 0f, 1f, 0f ) },
},
```

Without an entry, an optic, barrel, underbarrel or laser part goes to `OpticMountPos`, `BarrelMountPos`, `UnderbarrelMountPos` or `LaserMountPos`. Parts in other slots go to `BodyBone` itself.

If the model's own origin or direction is awkward, correct it once in the attachment with `ModelOriginOffset`, `ModelOriginAngles` and `ModelScale`, instead of on every gun.

### Red dot

[My Pistol](#give-it-more-sounds-slide-casings-red-dot-suppressor) and [My Rifle](#rifle) have working ones. What an optic needs:

| Field | Meaning |
| --- | --- |
| `ReticleTexture` | The dot. Every optic needs it, because it is also how the base knows an optic |
| `LensPos` | Middle of the glass **in the attachment model's own space**, so it is the same for every gun |
| `LensSize` | Width and height of the glass. The dot is cut off at its edge |
| `ReticleSize` | Width of the picture in units, seen from 100 units away. 0.6 is a small dot, 1.8 a holographic ring |
| `AdsFovOverride` | Zoom of the whole view while aiming. 90 is none |
| `HidesIronSights` | Sets the gun's `HideSightsBodyGroup` to choice 1, for folding sights or for a rail that appears under the optic |

If the file name ends in `_tint.png`, its white parts take the colour that the player picked for this sight. Any other picture keeps its own colours.

Then give the gun an entry in `AttachmentMounts` and one in `AimPoses`, both under the optic's id.

### Scope

An optic with `Magnification` above 1. Its lens shows a second, zoomed picture of the world.

```csharp
public static readonly CwAttachmentConfig VariableScope = new()
{
    Id = "mypack_variable_scope",
    DisplayName = "1.5-3x Scope",
    Slot = CwAttachmentSlot.Optic,
    AdsFovOverride = 64f,
    ReticleTexture = "mypack/reticles/cross_tint.png",
    // The mouse wheel zooms between these two while aiming. Leave MinMagnification out for a fixed scope.
    MinMagnification = 1.5f,
    Magnification = 3f,
    LensPos = new Vector3( 0.8f, 0f, 5.3f ),
    LensSize = new Vector2( 1.4f, 1.4f ),
    ModelPath = "mypack/models/variable_scope.vmdl",
};
```

- In the model, the glass at the eye has to use the material `scw/materials/lens/rt.vmat`. With any other material you get plain glass.
- `LensSize` is the real size of that glass. The picture is drawn for it.
- If the picture is on its side or upside down, that comes from how the glass was unwrapped. Correct it with `LensUv`: the first two numbers say which way "right" is in the UV map, the last two which way "down" is. The default `( 1, 0, 0, 1 )` is a normal unwrap, `( 0, -1, 1, 0 )` one that is turned by 90 degrees.
- Scopes ignore `ReticleSize`: the picture fills the lens.

A scope that is part of the gun works too. Leave out `ModelPath`, and `LensPos` is measured from `BodyBone` like the mounts.

### Suppressor and barrel sounds

`IsSuppressed = true` on an attachment does three things: the gun uses `SuppressedFireSound`, the muzzle flash goes away, and the tag in the menu says so.

Which sound a shot makes:

1. The gun starts with its own `FireSound` and `SuppressedFireSound`.
2. A mounted part with a `FireSound` or a `SuppressedFireSound` replaces that one. A longer barrel sounds different, with and without a suppressor.
3. If the gun is suppressed and there is a suppressed sound, that is played. Otherwise the normal one.

For a gun with a built-in suppressor, set `IsSuppressed = true` on the **weapon**. A part with `RemovesSuppressor = true`, such as a barrel without it, takes it off again. A mounted suppressor still counts then.

### Magazine and other bodygroups

`BodyGroups` sets choices on the gun's own model, in first person and in the world:

```csharp
BodyGroups = new() { ["magazines"] = 1, ["stock"] = 2 },
```

- Before each change, every group that any allowed attachment names goes back to choice 0. So **0 has to be the stock look**.
- Groups called `base` and `magazine` are always set back to 0. Call yours `magazines`, for example, if you want another choice to stay.
- Names that a gun does not have are ignored, so one attachment can serve several guns.
- A part with its own model that replaces the stock one usually needs a bodygroup choice that is empty, to hide the stock one.

`MagSizeBonus` can be negative. When a smaller magazine goes on, the rounds that no longer fit are lost.

### Foregrip

`IsForegrip = true` makes the left hand hold the part, in the pose from the weapon's `GripPose`. [My Rifle](#rifle) has a full one. It lists the bones of the left arm and hand with their places relative to `BodyBone`, in weapon space.

`ReloadCycle`, `ReloadEmptyCycle` and `DrawCycle` say how far through each animation, from 0 to 1, the hand goes back to the grip. Before that it does what the animation does.

A pose fits one gun and one grip shape. To get the numbers, pose the arm in your 3D program with the grip in place and write down each bone's transform relative to the body bone. Without a `GripPose`, a foregrip still changes the numbers and shows its model, but the hand stays where it was.

### Bipod

`IsBipod = true`. The player deploys it with Use when there is something to rest on. Recoil then falls to 30%, and the view can turn 30 degrees to each side.

- With its own model, its feet are measured from that model.
- As part of the gun's mesh, say where the feet are in `BipodFeet`, seen from `BarrelMountPos`.
- `DeployedBodyGroups` unfolds the legs: choices set while it is deployed, on the attachment's model if it has one, otherwise on the gun.

### Laser

`HasLaser = true` with `Slot = CwAttachmentSlot.Laser`. The player switches it with the laser key and picks its colour in the T menu. The base draws the beam and the dot for everyone. Usually it goes with a `HipSpreadMultiplier` below 1.

### Special ammunition

Attachments in the `Ammo` slot:

```csharp
// 20 darts instead of the gun's own pellets
new() { Id = "mypack_darts", DisplayName = "Dart Shells", Slot = CwAttachmentSlot.Ammo, PelletsOverride = 20, DamageMultiplier = 0.6f, PelletSpreadMultiplier = 0.75f };

// One heavy slug
new() { Id = "mypack_slug", DisplayName = "Slugs", Slot = CwAttachmentSlot.Ammo, IsSlug = true, PelletsOverride = 1, DamageMultiplier = 9f, PelletSpreadMultiplier = 0.1f, PenetrationMultiplier = 3f };
```

`DamageMultiplier` works on each pellet, so one slug for a gun of 12 pellets needs a big number. `IsSlug` lets it keep more of its damage at a distance.

### Grenade launcher

An underbarrel launcher brings its own ammo, reload and firing. Hold Use and press aim to switch to it. A right click on it in the T menu changes the round: explosive, buckshot or smoke.

```csharp
// MyLauncher.csx
CwRegistry.RegisterAttachment( MyLauncher.Config );

public static class MyLauncher
{
    public static readonly CwAttachmentConfig Config = new()
    {
        Id = "mypack_launcher",
        Pack = "My Pack",
        DisplayName = "Grenade Launcher",
        Slot = CwAttachmentSlot.Underbarrel,
        IsGrenadeLauncher = true,
        DrawSpeedMultiplier = 0.85f,
        SpeedDec = 3f,

        ModelPath = "cw2/models/attachments/md_m203/md_m203.vmdl",
        LauncherGrenadeModel = "cw2/models/weapons/grenade40/grenade40.vmdl",
        LauncherFireSound = "cw2/sounds/weapons/cw_m203/fire.sound",
        LauncherBuckshotSound = "cw2/sounds/weapons/cw_m203/fire_buck.sound",
        LauncherReloadSounds = new()
        {
            new() { Time = 0.3f, Sound = "cw2/sounds/weapons/cw_m203/open.sound" },
            new() { Time = 0.4f, Sound = "cw2/sounds/weapons/cw_m203/remove.sound" },
            new() { Time = 1.4f, Sound = "cw2/sounds/weapons/cw_m203/insert.sound" },
            new() { Time = 1.9f, Sound = "cw2/sounds/weapons/cw_m203/close.sound" },
        },
    };

    // For the gun: put it in LauncherHold. These numbers are the AR-15's.
    public static readonly CwLauncherHold Hold = new()
    {
        // The topmost bones of the left arm, and how far they move to reach the launcher (+Y forward here)
        ArmBones = new[] { "Bip01_L_Hand", "Bip01_L_ForeTwist" },
        ArmOffset = new Vector3( 0.08f, 3.45f, -2.15f ),
        Aim = new() { LocalPos = new Vector3( -2.481f, 0.562f, 0.24f ) },
    };
}
```

A gun that takes it needs `mypack_launcher` in `AllowedAttachmentIds`, a mount for it, and `LauncherHold = MyLauncher.Hold`.

The launcher model needs the sequences `idle`, `idle2fire`, `shoot1` and `reload`, and a bodygroup `hands` with an arm in choice 1, which replaces the gun's left arm while the launcher is in use. The base was fitted to the M203's shape: it adds a fixed offset and a turn of -90 degrees to the first-person model. Start from that model's origin, or expect to correct for it in the mount.

Damage (100), reach (800 units), speed, reload time (2.6 seconds) and the most grenades a player carries (5) are fixed in the base. Servers scale the damage with the Explosion rule.

### Conflicts and Requires

Both are on the **weapon**:

```csharp
// Mounting either takes the other off
Conflicts = new() { new() { A = "mypack_heavy_barrel", B = "mypack_grip" } },

// The laser needs one of these two on the gun first
Requires = new() { ["mypack_laser"] = new[] { "mypack_rail", "mypack_rail_long" } },
```

Two parts in the same slot never need a conflict. When a required part comes off, the part that needed it comes off too.

### Dropping an attachment in the world

A part can lie in the world as an item that unlocks it. That matters on servers that [lock attachments](#attachment-locks-levels-and-shops).

1. Make a prefab, for example `Assets/mypack/items/red_dot.prefab`: `Rigidbody` and `CwAttachmentItem` on the root with `AttachmentId` set, and a child with a `ModelRenderer` and a `BoxCollider`. The base sizes the box to the model.
2. Put its path in the config: `ItemPrefab = "mypack/items/red_dot.prefab"`.
3. Add it to a `.spawn` list.

---

## 7. Ammunition and bullets

A bullet in SCW flies: it takes time to arrive, drops, slows down, goes through thin walls and bounces off hard ones. The cartridge sets most of that.

### Built-in cartridges

| `AmmoType` | Name | Speed (m/s) | Concrete (cm) |
| --- | --- | --- | --- |
| `5.45x39` | 5.45×39 mm | 880 | 3.5 |
| `5.56x45` | 5.56×45 mm NATO | 880 | 3.5 |
| `7.62x39` | 7.62×39 mm | 880 | 5 |
| `7.62x51` | 7.62×51 mm NATO | 800 | 6 |
| `7.62x54r` | 7.62×54 mmR | 880 | 6.5 |
| `338` | .338 Lapua Magnum | 936 | 10 |
| `9x39` | 9×39 mm | 292 | 4 |
| `9x19` | 9×19 mm Parabellum | 400 | 2 |
| `9x18` | 9×18 mm Makarov | 315 | 1.5 |
| `9x17` | .380 ACP | 298 | 1.3 |
| `4.6x30` | 4.6×30 mm | 750 | 2.5 |
| `5.7x28` | 5.7×28 mm | 520 | 2.5 |
| `44` | .44 Magnum | 414 | 3 |
| `45acp` | .45 ACP | 285 | 1.8 |
| `50ae` | .50 AE | 470 | 3 |
| `12g` | 12 Gauge | 381 | 1.2 |

`MuzzleVelocity` on the weapon replaces the cartridge's speed, for a short or a long barrel. An `AmmoType` that nobody registered gives default numbers and a [warning](#14-when-something-does-not-work).

### Your own cartridge and its ammo box

```csharp
// MyAmmo.csx
CwRegistry.RegisterAmmo( MyAmmo.Config );

public static class MyAmmo
{
    public static readonly CwAmmoConfig Config = new()
    {
        Id = "mypack_6.8x51",
        DisplayName = "6.8×51 mm",
        // Millimetres. The length and the width decide the range.
        BulletDiameter = 7.04f,
        CaseLength = 51f,
        // The empty case that flies out: length and width
        Casing = new Vector2( 51f, 11.9f ),
        MuzzleVelocity = 915f,
        // Centimetres of concrete
        Penetration = 7f,
        TracerEvery = 5,
    };
}
```

That is enough for guns to use it. The Q menu's Ammunition page also shows an ammo can for it, once two files exist:

1. The prefab `Assets/scw/ammo/small_<id>.prefab`, where every dot of the id becomes an underscore: `small_mypack_6_8x51.prefab`. This is the one file you put in SCW's folder. It has a `Rigidbody` and a `CwAmmoBox` with your `AmmoType` on the root, and a child with a `ModelRenderer` and a `ModelCollider`.
2. A `.spawn` list that names it.

Anywhere else, such as in a map, a `CwAmmoBox` works in any prefab:

| Property | Meaning |
| --- | --- |
| `AmmoType` | A cartridge's id. Empty feeds every gun and grenade, `grenade` only grenades |
| `Magazines` | How many magazines it holds. -1 never runs out |

One press of Use gives one magazine, until the player carries the gun's `MaxReserveMagazines`.

### Range, walls and ricochets

- **Range.** A bullet loses half its speed over its effective range, which is `(CaseLength × 10 - BulletDiameter × 5)` in metres. Damage falls with the distance and never below 20%.
- **Walls.** `Penetration` is how many centimetres of concrete it gets through, up to four walls. Every other material is a multiple of that:

| Surface name contains | Deeper than concrete | Ricochets |
| --- | --- | --- |
| `metal.sheet` | 4 | yes |
| `metal` | 0.18 | yes |
| `steel` | 0.18 | yes |
| `brick` | 2 | yes |
| `stone` | 0.8 | yes |
| `concrete` | 1 | yes |
| `sand` | 2.2 | no |
| `dirt` | 3.5 | no |
| `grass` | 3.5 | no |
| `mud` | 3.5 | no |
| `gravel` | 2.2 | no |
| `wood` | 7 | yes |
| `plaster` | 12 | no |
| `cardboard` | 30 | no |
| `glass` | 3 | no |
| `plastic` | 8 | yes |
| `rubber` | 5 | yes |
| `fabric` | 30 | no |
| `flesh` | 10 | no |
| anything else | 1 | yes |

The first line that matches counts, so `metal.sheet` is above `metal`. Add your own materials at the front:

```csharp
CwWallMaterials.All.Insert( 0, new CwWallMaterial { Name = "sandbag", Depth = 2f, Bounces = false } );
```

- **Ricochets.** A bullet that hits a hard surface at a shallow angle can bounce, twice at most. Pellets never do.
- Servers can switch both off.

---

## 8. Sounds

### A .sound file that can be heard

Every sound in the configs is the path of a `.sound` file, not of the `.wav`. This is a gunshot that carries about 200 metres:

```json
{
  "UI": false,
  "Volume": "1.00,1.00,0",
  "Pitch": "0.97,1.03,1",
  "Decibels": 85,
  "SelectionMode": "Random",
  "Sounds": [
    "mypack/sounds/rifle_1.wav",
    "mypack/sounds/rifle_2.wav",
    "mypack/sounds/rifle_3.wav"
  ],
  "Distance": 7874,
  "FalloffMode": "Curve",
  "Falloff": [
    { "x": 0.0, "y": 1.0, "in": 0.0, "out": -5.064, "mode": "Mirrored" },
    { "x": 0.125, "y": 0.45, "in": 3.3, "out": -3.3, "mode": "Mirrored" },
    { "x": 0.2, "y": 0.25, "in": 1.5, "out": -1.5, "mode": "Mirrored" },
    { "x": 0.35, "y": 0.13, "in": 0.48, "out": -0.48, "mode": "Mirrored" },
    { "x": 0.5, "y": 0.075, "in": 0.28, "out": -0.28, "mode": "Mirrored" },
    { "x": 0.75, "y": 0.025, "in": 0.14, "out": -0.14, "mode": "Mirrored" },
    { "x": 1.0, "y": 0.0, "in": 0.06, "out": 0.0, "mode": "Mirrored" }
  ]
}
```

- `Distance` is in units, and 39.37 units are a metre. In the curve, `x` is the share of that distance and `y` the loudness there.
- **Set both `FalloffMode` and `Falloff`.** Without a curve the engine uses a physical model in which even a gunshot is almost silent a few steps away.
- Several entries in `Sounds` with `"SelectionMode": "Random"` play a random take each time. Three or four takes stop automatic fire from sounding like a machine. The small range in `Pitch` helps too.
- Keep the wave files mono, or they have no direction.

Starting points: 7874 units and 85 dB for a gunshot, 2362 for a suppressed one, 600 and 68 dB for handling sounds such as a magazine.

### Sounds in an animation

`AnimSounds` plays sounds at set times in an animation, by its sequence name:

```csharp
AnimSounds = new()
{
    ["reload"] = new()
    {
        new() { Time = 0.51f, Sound = "mypack/sounds/mag_out.sound" },
        new() { Time = 1.18f, Sound = "mypack/sounds/mag_in.sound" },
    },
},
```

- `Time` is in seconds at the animation's own speed. If `ReloadSpeed` or an attachment makes it faster, the sounds follow.
- A sequence listed here no longer uses `MagOutSound`, `MagInSound`, `BoltSound` or `DrawSound`. Use those four for a first version, and this once the timing matters.
- Without `AnimSounds`: `MagOutSound` plays at 16% of the reload, `MagInSound` at 54%, `BoltSound` at 80% when the gun was empty. `ReloadSound` is only used if there is neither `MagOutSound` nor `MagInSound`.

### Sounds that come with the base

Use these freely in your addon. They are in `scw/sounds/`:

`cloth_1`, `foley_light1`, `foley_medium1` (moving a gun), `pinpull`, `grenade_bounce`, `smoke_pop`, `flash_bang`, `flash_ring`, `dry_fire`, `selector`, `switch1`, `attach`, `detach`, `holster`, `sightraise1`, `sightlower1`, `bullet_crack`, `bullet_whizz`.

The base already plays the sounds for switching the fire mode, attaching parts, aiming, an empty trigger and bullets flying past. You do not add those.

---

## 9. Changing another addon's guns

Registering an id again replaces what was there, and configs can be changed after they are registered. But the order in which the addons run their top-level lines is not fixed, so a line such as `CwRegistry.GetWeapon( "ak74" )` at the top of your script can come too early and find nothing.

Do it when the scene starts instead. By then every addon has registered its things:

```csharp
// MyPatches.csx
// Puts My Rifle's scope and suppressor on the AK-74 of CW 2.0 Weapons, and makes that gun hit harder
public sealed class MyPatches : GameObjectSystem
{
    public MyPatches( Scene scene ) : base( scene )
    {
        var ak = CwRegistry.GetWeapon( "ak74" );
        // The other addon is not enabled
        if ( ak == null ) return;

        ak.Damage = 36f;

        Offer( ak, "mypack_scope", MyRifleParts.Mounts["mypack_scope"] );
        Offer( ak, "mypack_rifle_suppressor", MyRifleParts.Mounts["mypack_rifle_suppressor"] );
    }

    static void Offer( CwWeaponConfig gun, string id, CwAttachmentMount mount )
    {
        // Runs again with every scene
        if ( !gun.AllowedAttachmentIds.Contains( id ) ) gun.AllowedAttachmentIds.Add( id );
        gun.AttachmentMounts[id] = mount;
    }
}
```

- Set values, do not multiply them. `ak.Damage *= 1.2f` would grow with every new scene.
- It has to run on every machine, which a `GameObjectSystem` does. If only the host changed the numbers, the players' own shots would look different from what the host counts.
- Some packs share one list between several guns. Adding an id to it then offers it on all of them.
- Aim poses belong to the weapon's class, not to its config. For an **optic** on someone else's gun, set `AimPosOffset` and `AimAngOffset` on the attachment. Without a pose of its own it is aimed with the "irons" pose plus these.

---

## 10. For game makers

### Hooks

These fields connect SCW to your gamemode without changing SCW. Set them once, for example in a `GameObjectSystem` as above.

```csharp
// MyGameHooks.csx
public sealed class MyGameHooks : GameObjectSystem
{
    public MyGameHooks( Scene scene ) : base( scene )
    {
        // No shooting in a safezone. Asked on the shooter's machine and on the host, with the object that holds the gun.
        CwWeaponBase.Shared.ExternalFireBlockPredicate = holder => holder.Tags.Has( "safezone" );

        // Who may change SCW's server rules, besides the host
        CwServerRules.Shared.ExternalAdminCheck = connection => connection.HasPermission( "admin" );

        // Your own health for the HUD of SCW, from 0 up. Below zero shows none.
        CwHud.Shared.HealthSource = () => -1f;

        // Hides that HUD, for example during a cutscene
        CwHud.Shared.Hidden = false;
    }
}
```

| Hook | Where it runs | What for |
| --- | --- | --- |
| `CwWeaponBase.Shared.ExternalFireBlockPredicate` | Shooter and host | Return true to stop the holder from firing |
| `CwWeaponBase.Shared.HitObjectListeners` | Host | A list of functions that get each object a bullet hit, such as a door of a base |
| `CwWeaponBase.Shared.HitmarkerListeners` | Shooter | A list of functions called on a confirmed hit, with true for a headshot |
| `CwWeaponBase.Shared.LocalActiveWeapon` | Each player | The SCW weapon in this player's hands, or null |
| `CwWeaponBase.Shared.MenuIsOpen` | Each player | Whether the T menu is open |
| `CwServerRules.Shared.ExternalAdminCheck` | Host and asker | Who counts as an admin |
| `CwHud.Shared.HealthSource`, `.Hidden` | Each player | Health shown, HUD off |

The two lists are lists, not events, because scripts cannot use `+=` on events. Add your function once and remove it when you are done:

```csharp
// MyRaidDoor.csx
[Title( "Raid Door" )]
public sealed class MyRaidDoor : Component
{
    [Property] public float Strength { get; set; } = 50f;

    Action<GameObject> _onHit;

    protected override void OnEnabled()
    {
        _onHit = Hit;
        CwWeaponBase.Shared.HitObjectListeners.Add( _onHit );
    }

    protected override void OnDisabled() => CwWeaponBase.Shared.HitObjectListeners.Remove( _onHit );

    // Only the host calls these
    public void Hit( GameObject target )
    {
        if ( target != GameObject || --Strength > 0f ) return;
        GameObject.Destroy();
    }
}
```

### Attachment locks: levels and shops

An admin locks attachments in the Q menu under Admin. A locked attachment only goes on for players who have it. Your gamemode decides who that is:

```csharp
// On the host, for example when a player reaches level 5
CwAttachmentLocks.Grant( connection, "mypack_scope" );

// Takes it away again, also off their guns
CwAttachmentLocks.Revoke( connection, "mypack_scope" );

// On any machine
bool mayUse = CwAttachmentLocks.Has( connection, "mypack_scope" );
bool locked = CwAttachmentLocks.IsLocked( "mypack_scope" );

// From an admin's machine: lock or unlock one, or all with an empty id
CwAttachmentLocks.RequestLock( "mypack_scope", true );
```

The locks are saved. What players **have** lasts until the session ends, through death and reconnecting. So save it in your gamemode and call `Grant` again when a player joins.

### Server rules

Admins change these in the Q menu. Your code reads them with `CwServerRules.Get( CwServerRules.Damage )` or `IsOn( … )`, and asks for a change with `RequestSet( rule, value )`. The host checks that the caller is an admin.

| Constant | Id | Default | From, to | What it does |
| --- | --- | --- | --- | --- |
| `Reload` | `reload` | 1 | 0.25, 3 | Reload speed |
| `AimSpeed` | `aimspeed` | 1 | 0.25, 3 | How fast guns are raised |
| `BulletSpeed` | `bulletspeed` | 1 | 0.25, 3 | Bullet speed |
| `SmokeTime` | `smoketime` | 1 | 0.5, 4 | How long smoke stays |

Rules that go from 0 to 1 are switches. The base applies them after the attachments, so never multiply by them in a config.

### NPC guns

An NPC can carry any SCW gun. Players pick one in the C menu's bar under "SCW", and it goes to the NPCs they spawn. A gun is in that list when its prefab has `UsableByNpcs` on and it is a gun, not a grenade or a "Melee" weapon. NPCs that Sandbox gives a fixed weapon keep it.

- The `Npc` block of the prefab sets range, burst length, rests and aim, as for Sandbox's own guns.
- NPC damage has its own rule, 35% by default.
- Semi-automatic guns fire at most five shots a second in an NPC's hands.
- The host runs an NPC's gun. In your own weapon code, test with `IsMine`, never with `!IsProxy`: on the host an NPC's gun is not a proxy either, and it would react to the host's keys.

### Player preferences and keys

Players set these in the Q menu under Preferences and Controls. They are per computer. You can read them in your own interface:

- `CwPreferences.LookSensitivity( weapon )` is the mouse multiplier with this gun, aim and scope.
- `CwPreferences.GetReticleColor( sightId )`, `GetCrosshairColor()`, `HudShown()`.
- `CwBinds.Pressed( CwBinds.FireMode )`, `CwBinds.Down( … )` and `CwBinds.Label( … )` follow the player's own key settings. Use them, not fixed keys, for prompts.

| Action | Default key | Constant |
| --- | --- | --- |
| Customise weapon | T | `CwBinds.Menu` |
| Fire mode | B | `CwBinds.FireMode` |
| Laser | L | `CwBinds.Laser` |
| Grenade launcher | Use + aim | `CwBinds.Launcher` |
| Quick grenade | H | `CwBinds.QuickGrenade` |
| Bipod | Use | `CwBinds.Bipod` |
| High ready, while aiming | Use twice | `CwBinds.HighReady` |
| Check ammo | Hold Reload | `CwBinds.CheckAmmo` |
| Scope zoom | Mouse wheel | `CwBinds.ZoomIn`, `CwBinds.ZoomOut` |

### Save files

In Sandbox's data folder: `scw_preferences.json`, `scw_controls.json` and `scw_presets.json` on each player's computer, `scw_server.json` and `scw_attachment_locks.json` on the host's. A damaged file is kept as `<name>_damaged.json`, and the base starts with defaults.

---

## 11. Own code in a weapon

### Useful members

Your class inherits these from `CwWeaponBase`:

| Member | Meaning |
| --- | --- |
| `Config` | This gun's config |
| `ComputeEffectiveStats()` | The numbers with attachments and server rules applied |
| `EquippedAttachments` | Ids of what is on it |
| `ShotsInMagazine`, `HasChamberedRound`, `ReserveAmmo`, `HasAnyAmmo` | Its ammunition |
| `ActiveFireMode`, `IsAiming`, `LaserOn` | Its state |
| `IsBusy`, `IsCwReloading` | It cannot fire now |
| `IsMine` | This machine plays this gun, and a player holds it |
| `HeldByNpc`, `IsGun` | Who holds it, what it is |
| `PlayHeld( sound )` | Plays a sound at the gun, on this machine |
| `PlayViewModelAnim( name, looping, speed )` | Plays a first-person sequence |
| `IsFireBlocked()` | The fire block hook says no |
| `GiveReserve( rounds )` | Host: gives spare rounds |
| `HostToggle( id )` | Host: puts an attachment on or takes it off |
| `Shared.Deal( target, damageInfo )` | Host: deals damage |
| `RpcConfirmHit( headshot )` | Host: shows the shooter a hit marker |
| `FindEquipped( … )` | The first mounted attachment that fits a test |

You can override `CanPrimaryAttack`, `PrimaryAttack`, `OnControl` and `OnUpdate`. Call the base version, unless you replace it on purpose as [the knife](#melee-weapon) does.

This rifle hits harder the fewer rounds are left. It needs no override at all, only the config of the moment:

```csharp
// MyLastRounds.csx
[Title( "Last Rounds" )]
public sealed class MyLastRounds : Component
{
    // Put it next to your weapon component. Writes a line when the magazine runs low.
    int _last = -1;

    protected override void OnUpdate()
    {
        var gun = Components.Get<CwWeaponBase>();
        if ( !gun.IsValid() || !gun.IsMine || gun.ShotsInMagazine == _last ) return;
        _last = gun.ShotsInMagazine;
        if ( _last <= 5 ) Log.Info( $"{gun.Config.DisplayName}: {_last} left" );
    }
}
```

### Multiplayer rules

- **The host decides.** Damage, ammo, attachments and grenades change on the host. A player's machine shows things and asks.
- **Never trust what a client sends.** An `[Rpc.Host]` or `[Rpc.Broadcast]` can be called by a cheater with any arguments, as often as they like. Check `CalledByOwner`, check the numbers again on the host, and limit the rate:

```csharp
readonly CwRateLimit _limit = new();

[Rpc.Broadcast]
void RpcSomething()
{
    // 4 a second for as long as they keep coming, 4 at once after a hitch
    if ( !CalledByOwner || !_limit.Allows( 4f, 4f ) ) return;
}
```

- **Deal damage with `Shared.Deal`.** The base refuses any other damage that names an SCW weapon, because that is how cheats deal it.

### What scripts cannot do

Addon scripts (`.csx`) are not normal C#. These compile in your head but not in the game, or stop at run time. One error in one file switches off your **whole addon**, so test after every step.

| Not possible | Instead |
| --- | --- |
| Generic methods of your own | Write one per type |
| `GameObjectSystem<T>` | `GameObjectSystem` |
| `partial class` over several files | One file, or two classes |
| Tuples as fields, return values or assignments | A small class |
| More than 7 arguments in a call | Pass an object |
| Enums inside classes | Enums at the top level |
| `public static` fields that change | A state class in a `public static readonly` field |
| Private methods called on another object or through a subclass ("Call … is unavailable") | Make them public |
| `+=` on the engine's events | Override a method, or ask each frame |
| `IDamageable` on your own component | `HitObjectListeners` |
| `ResourceLibrary`, `ConsoleSystem`, `Model.Parts` | Load by path |
| `Sound.Play( path )` without a position | `PlayHeld( path )`, or pass one; it plays at the middle of the map otherwise |

After a change, stop and start Play. Changes to `static readonly` configs need an editor restart.

---

## 12. Reference

### CwWeaponConfig

| Field | Default | Meaning |
| --- | --- | --- |
| **Identity** | | |
| `Id` | `""` | Unique. The prefab's `ConfigId` refers to it |
| `Pack` | `""` | Name of the Q menu sub-tab. Empty: only under All |
| `Icon` | `""` | Q menu picture (.png). Empty: a plain one |
| `DisplayName` | `"Unnamed Weapon"` | Name for players |
| `Category` | `"Assault Rifle"` | Line under the name. "Melee" has [a meaning](#hidden-rules) |
| `Slot` | 3 | Number key. By habit: 2 pistols, 3 rifles and heavy, 4 SMGs and shotguns, 5 grenades, 6 knives. 2 also makes it a pistol |
| `AmmoType` | `""` | [Cartridge](#built-in-cartridges) id |
| `SpeedDec` | 0 | Units per second taken off the holder's speed: the weight |
| **Models and positions** | | |
| `WorldModelPath` | `""` | World model. Also what a thrown grenade looks like |
| `BodyBone` | `""` | Bone of the gun's frame. Positions are measured from it |
| `GunFrame` | 0, 0, 0 | Turns the bone's axes to +X forward, +Y left, +Z up |
| `BodyCentre` | none | For things without a barrel: the middle, from `BodyBone` |
| `HipPos` | 0, 0, 0 | Offset of the gun in view, not aiming |
| `HipAng` | 0, 0, 0 | The same, turned |
| `SprintPos` | 0.4, 0.8, -1.1 | Offset while sprinting. The default is a rifle's |
| `SprintAng` | 9, 26, -14 | The same, turned |
| `AimPos` |  | Set from `AimPoses` |
| `AimAng` |  | Set from `AimPoses` |
| `CustomizePos` |  | Set by the T menu |
| `CustomizeAng` |  | Set by the T menu |
| `BarrelMountPos` | 18, 0, 1.2 | Muzzle, and the place of barrel parts without their own mount |
| `OpticMountPos` | 2, 0, 2.4 | Place of optics without their own mount |
| `UnderbarrelMountPos` | 9.5, 0, -0.4 | The same for underbarrel parts |
| `LaserMountPos` | 11, 0, 2.2 | The same for lasers |
| `EjectPos` | none | Ejection port. None: no cases |
| `SpareMagazineBones` | empty | Bones of loose reload parts, hidden in the T menu |
| `HideSightsBodyGroup` | `""` | Bodygroup set to 1 while an optic with `HidesIronSights` is on, else 0 |
| **Attachments** | | |
| `AllowedAttachmentIds` | empty | What fits this gun |
| `AttachmentMounts` | empty | [Where each part sits](#where-a-part-sits) |
| `Conflicts` | empty | Pairs that cannot be on together |
| `Requires` | empty | Parts that need one of the listed ones first |
| `LauncherHold` | none | How the gun is held with a [launcher](#grenade-launcher) |
| **Sounds** | | |
| `FireSound` | `""` | A shot |
| `SuppressedFireSound` | `""` | A suppressed shot. Empty: the normal one |
| `IsSuppressed` | false | A suppressor is built in |
| `MagOutSound` | `""` | 16% into a reload |
| `MagInSound` | `""` | 54% into a reload |
| `BoltSound` | `""` | 80% into a reload from empty |
| `ReloadSound` | `""` | One sound for the whole reload. Only without the two magazine sounds |
| `DrawSound` | `""` | Taking it out |
| `BounceSound` | `""` | A thrown grenade that hits something |
| `ExplodeSound` | `""` | Added to a grenade's effect |
| `AnimSounds` | empty | [Timed sounds](#sounds-in-an-animation) per sequence |
| **Animations** | | |
| `AnimIdle` | `"idle"` | Sequence at rest |
| `AnimFire` | `"shoot1"` | A shot, or a grenade's throw |
| `AnimFireVariants` | empty | One is picked for each shot |
| `AnimReload` | `"reload"` | Reload with a round left |
| `AnimReloadEmpty` | `"reload"` | Reload from empty |
| `AnimDraw` | `"draw"` | Taking it out |
| `AnimPinPull` | `""` | A grenade's pin |
| `ReloadSpeed` | 1 | Speed of the reload animation. Above 1 is quicker |
| `DrawSpeed` | 1 | Speed of the draw animation |
| `FireAnimSpeed` | 1 | Speed of the firing animation |
| `HipFireAnimation` | false | Play `AnimFire` when not aiming |
| `AimFireAnimation` | false | Play it when aiming |
| **Kick, bolt and cases** | | |
| `AimKick` | true | Push the gun while aiming. Off for pistols |
| `KickPosScale` | 1, 1, 1 | Scales the push back, sideways, down. Zero if the animation has it |
| `KickAngScale` | 1, 1, 1 | Scales the turn: pitch, yaw, roll |
| `BoltBone` | `""` | Bolt or slide that jumps back with each shot |
| `BoltOffset` | 0, 0, 0 | How far. Only its length counts, the direction is always back along the barrel |
| `BoltReturnSpeed` | 40 | Units per second on the way back |
| `BoltHoldsOpen` | false | Stays back when empty |
| `EjectDelay` | 0 | Seconds into the firing animation until the case comes out, for pump and bolt actions |
| `ReloadEjectTime` | 0 | For revolvers: seconds into the reload when all cases drop. 0: one with each shot |
| **Shooting** | | |
| `Damage` | 25 | Per bullet or pellet, or in the middle of an explosion |
| `HeadshotMultiplier` | 2 | Times damage on the head |
| `FireRateRpm` | 600 | Rounds per minute |
| `FireModes` | `{ Semi }` | `Safe`, `Semi`, `Burst`, `Auto`. Starts with the first |
| `BurstCount` | 3 | Rounds per burst |
| `MuzzleVelocity` | 0 | Metres per second. 0: the cartridge's |
| `Pellets` | 1 | Hits per shot. Above 1: a shotgun |
| `PelletSpreadDegrees` | 0 | How far the pellets scatter |
| `HipSpreadDegrees` | 2 | Spread from the hip |
| `AimSpreadDegrees` | 0.3 | Spread aiming |
| `SpreadPerShot` | 0.5 | Added by each shot |
| `MaxSpreadInc` | 4 | Most that can build up |
| `SpreadRecoveryPerSecond` | 3 | How fast it goes away |
| `VelocitySpreadSensitivity` | 0.008 | Added per unit per second of walking |
| `RecoilPitch` | 1.2 | Kick upwards |
| `RecoilYaw` | 0.5 | Kick sideways |
| `AdsFov` | 68 | View while aiming, in degrees. 90 is no zoom |
| `SwayIntensity` | 1 | How much the gun lags behind the view |
| `BobIntensity` | 1 | How much it moves while walking |
| **Ammunition and reload** | | |
| `MagazineSize` | 30 | Rounds in a magazine |
| `Chamberable` | true | Holds one more in the chamber |
| `StartingReserveAmmo` | 90 | Spare rounds at the start |
| `MaxReserveMagazines` | 8 | Most spare magazines from ammo boxes |
| `ReloadTimeTactical` | 2.1 | Seconds with a round left. Never shorter than the animation |
| `ReloadTimeEmpty` | 2.6 | Seconds from empty. Never shorter than the animation |
| `ShellReload` | false | One shell at a time, with the six fields below |
| `AnimReloadStart` | `"start_reload"` | Opening clip |
| `AnimInsert` | `"insert"` | One shell |
| `AnimReloadEnd` | `"after_reload"` | Closing clip, only if the gun was empty |
| `ReloadStartTime` | 0.5 | Seconds of the opening, before `ReloadSpeed` |
| `InsertShellTime` | 0.5 | Seconds per shell |
| `ReloadFinishTime` | 0.5 | Seconds of the closing |
| **Grenades** | | |
| `IsProjectile` | false | Thrown instead of fired |
| `GrenadeEffect` | Explode | `Explode`, `Smoke`, `Flash` |
| `ProjectileFuseSeconds` | 3 | Seconds until it goes off |
| `ProjectileRadius` | 260 | Reach of the blast or the flash, or size of the smoke |

### CwAttachmentConfig

| Field | Default | Meaning |
| --- | --- | --- |
| **Identity** | | |
| `Id` | `""` | Unique over all addons |
| `Pack` | `""` | Name of the Q menu sub-tab |
| `Icon` | `""` | Picture (.png). Empty: a plain one |
| `DisplayName` | `"Attachment"` | Name for players |
| `Slot` | Optic | [Slot](#slots). One attachment each |
| `ItemPrefab` | `""` | [Item](#dropping-an-attachment-in-the-world) that lies in the world |
| **Model** | | |
| `ModelPath` | `""` | The part's model. Empty: none, only bodygroups or numbers |
| `ModelOriginOffset` | 0, 0, 0 | Moves the model's own origin |
| `ModelOriginAngles` | 0, 0, 0 | Turns the model to +X forward, +Z up |
| `ModelScale` | 1 | Size, times the mount's `Scale` |
| `BodyGroups` | empty | [Bodygroups](#magazine-and-other-bodygroups) set on the gun |
| **Numbers, multiplied** | | |
| `DamageMultiplier` | 1 | Damage |
| `FireRateMultiplier` | 1 | Rate of fire |
| `RecoilMultiplier` | 1 | Recoil |
| `SpreadMultiplier` | 1 | Hip and aim spread |
| `HipSpreadMultiplier` | 1 | Hip spread |
| `AimSpreadMultiplier` | 1 | Aim spread |
| `SpreadPerShotMultiplier` | 1 | Spread added per shot |
| `MaxSpreadMultiplier` | 1 | Most spread that builds up |
| `MoveSpreadMultiplier` | 1 | Spread from moving |
| `DrawSpeedMultiplier` | 1 | Draw speed. Above 1 is quicker |
| `ReloadSpeedMultiplier` | 1 | Reload speed. Above 1 is quicker |
| `MouseSensMultiplier` | 1 | Mouse sensitivity with this gun out |
| `SwayMultiplier` | 1 | Sway |
| `VelocityMultiplier` | 1 | Bullet speed |
| `PenetrationMultiplier` | 1 | Penetration |
| `PelletSpreadMultiplier` | 1 | Pellet scatter |
| **Numbers, added or replaced** | | |
| `SpeedDec` | 0 | Added to the weapon's weight. Can be negative |
| `MagSizeBonus` | 0 | Added to the magazine. Can be negative |
| `PelletsOverride` | 0 | Pellets instead of the gun's own. 0: keep |
| `IsSlug` | false | Keeps more damage past 50 m |
| **Sound** | | |
| `IsSuppressed` | false | It is a suppressor |
| `FireSound` | `""` | Replaces the gun's while on |
| `SuppressedFireSound` | `""` | Replaces the gun's suppressed one |
| `RemovesSuppressor` | false | Takes off a built-in suppressor |
| **Optic** | | |
| `ReticleTexture` | `""` | The dot or cross. Needed on every optic |
| `ReticleSize` | 0.6 | Width in units at 100 units. Not for scopes |
| `LensPos` | 0, 0, 0 | Middle of the glass in the model's own space |
| `LensSize` | 1, 1 | Width and height of the glass |
| `LensUv` | 1, 0, 0, 1 | Turns a scope's picture upright |
| `Magnification` | 1 | Above 1: a scope |
| `MinMagnification` | 0 | Lowest zoom of a variable scope. 0: fixed |
| `AdsFovOverride` | 0 | View while aiming, instead of the gun's `AdsFov` |
| `AimPosOffset` | 0, 0, 0 | Added to the aim pose |
| `AimAngOffset` | 0, 0, 0 | Added to the aim pose's turn |
| `HidesIronSights` | false | Switches the gun's `HideSightsBodyGroup` |
| **Laser, grip, bipod** | | |
| `HasLaser` | false | Has a laser |
| `IsForegrip` | false | The left hand holds it, in the weapon's `GripPose` |
| `IsBipod` | false | Can be deployed |
| `BipodFeet` | -4, 0, -9 | Feet of a bipod without its own model, from `BarrelMountPos` |
| `DeployedBodyGroups` | empty | Bodygroups while deployed |
| **Launcher** | | |
| `IsGrenadeLauncher` | false | Is a [grenade launcher](#grenade-launcher) |
| `LauncherFireSound` | `""` | Its shot |
| `LauncherBuckshotSound` | `""` | Its buckshot. Empty: the one above |
| `LauncherGrenadeModel` | `""` | What flies out |
| `LauncherReloadSounds` | none | Timed sounds of its reload |

### CwAmmoConfig

| Field | Default | Meaning |
| --- | --- | --- |
| `Id`, `DisplayName` | | What `AmmoType` refers to, and the name in menus |
| `BulletDiameter`, `CaseLength` | 5.56, 45 | Millimetres. They set `EffectiveRange`, which you can only read |
| `Casing` | 45 × 9.6 | Length and width of the empty case, in millimetres |
| `MuzzleVelocity` | 800 | Metres per second, for guns without their own |
| `Penetration` | 3.5 | Centimetres of concrete |
| `TracerEvery` | 3 | Every this many rounds is a tracer. 0 is never |

### Smaller types

| Type | Fields |
| --- | --- |
| `CwAttachmentMount` | `BoneName`, `LocalPos`, `LocalAng`, `Scale` (1). Used for mounts, aim poses, grip bones and `WorldBodyFrame` |
| `CwGripPose` | `ReloadCycle`, `ReloadEmptyCycle`, `DrawCycle`, `Bones` |
| `CwLauncherHold` | `ArmBones`, `ArmOffset`, `Aim` |
| `CwTimedSound` | `Time`, `Sound` |
| `CwAttachmentConflict` | `A`, `B` |
| `CwWallMaterial` | `Name`, `Depth` (1), `Bounces` (true) |
| `CwFireMode` | `Safe`, `Semi`, `Burst`, `Auto` |
| `CwGrenadeEffect` | `Explode`, `Smoke`, `Flash` |
| `CwAttachmentSlot` | `Optic`, `Barrel`, `Underbarrel`, `Magazine`, `Spring`, `Stock`, `Laser`, `Ammo`, `Receiver` |

### CwPosedWeapon

| Override | Meaning |
| --- | --- |
| `DefaultConfig` | Required. Your config. The base also registers it if nobody has, and fills in an empty `ConfigId` |
| `AimPoses` | "irons" is required. An optic's id is the pose with that optic. "irons+part" is the iron sights while that part is on |
| `GripPose` | The left hand on a foregrip |
| `WorldBodyFrame` | Where `BodyBone` would be in a world model that lacks it, and how much bigger that model is |

### CwRegistry

| Method | Meaning |
| --- | --- |
| `RegisterWeapon`, `RegisterAttachment`, `RegisterAmmo` | Adds one. The same id again replaces it, for good. An empty id is ignored without a message |
| `GetWeapon`, `GetAttachment`, `GetAmmo` | By id, or null |
| `GetAllWeapons`, `GetAllAttachments`, `GetAllAmmo` | Everything |
| `Warn( message )` | A console warning that shows only once |

### Hidden rules

Things that depend on a name or a number and are easy to miss:

- `Slot = 2` makes a pistol: it ignores the X of its aim poses, and the arms swing while it is lowered.
- `Category = "Melee"` switches off the ammo tag, dry fire, aiming sounds, quick grenades and NPC use, and lets the player use the flashlight.
- An `AimPoses` without "irons" leaves the iron sights in the wrong place.
- `"attachment+part"` in `AttachmentMounts` moves an attachment while a part is on; a `Receiver` part wins. `"irons+part"` in `AimPoses` does the same for the iron sights.
- `_tint.png` at the end of a reticle's name lets players colour it.
- The bodygroups `base` and `magazine` always go back to choice 0.
- `CustomizePos`, `CustomizeAng`, `AimPos` and `AimAng` are overwritten by a `CwPosedWeapon` (the aim pair only if it has `AimPoses`). Setting them does nothing.
- The spread you set is not the whole spread. Guns with one bullet get 1.4 times their hip and aim spread, 0.3 times `SpreadPerShot` and 0.4 times `MaxSpreadInc`. The first aimed shot after a pause has none.
- Recoil gets less while crouching (75%), aiming (85%), resting on something (50%) or on a bipod (30%).

---

## 13. Publishing

1. Set the type to Addon and the parent package to `facepunch.sandbox`, and check [Resources](#project-settings).
2. Publish to the Workshop from the editor. New items start as Unlisted, so you can test with friends first.
3. On the Steam page, add **SCW Base** as a required item. The editor does not do that for you.
4. Add any other addon whose files you use. The examples here use CW 2.0 Weapons, so replace those paths or require that addon.
5. Test with a second player. With an addon that is not published, a player who joins gets the scripts but not the models and sounds.
6. A dedicated server lists every addon it needs, SCW Base included.

Only publish models, sounds and pictures that you may share.

---

## 14. When something does not work

Look in the console first. Messages from the base start with `SCW:` and show once per session.

| Message | What to do |
| --- | --- |
| `weapon "…" has AmmoType "…", which is not registered. It shoots with default numbers.` | Typo, or the cartridge's `RegisterAmmo` is missing |
| `weapon "…" allows attachment "…", which is not registered. It is left out.` | Typo, or the attachment's addon is not enabled |
| `"…" has ConfigId "…", which is not registered.` | The prefab's `ConfigId` is not your config's `Id` |
| `the AimPoses of weapon "…" have no "irons" entry, so its iron sights do not line up.` | Add it |
| `ammo box "…" has AmmoType "…", which is not registered. No gun can use it.` | Typo in the ammo box |
| `item "…" has AttachmentId "…", which is not registered.` | Typo in the item's prefab |

| Problem | Cause |
| --- | --- |
| Errors about `CwRegistry` or `CwPosedWeapon` not being found | SCW Base is not enabled |
| None of your weapons are there | A script error switched off your addon. The first error in the console is the one that counts |
| The gun is in the Q menu but does not spawn | No `.spawn` list names its prefab |
| It spawns empty or without a model | A new prefab: restart the editor once. Or the models belong to an addon that is not enabled |
| A changed number does nothing | `static readonly` configs reload with the editor. Or the number is one of [those in the prefab that do not count](#which-prefab-numbers-count) |
| Everything on the gun points the wrong way | `GunFrame` |
| Attachments float in the world but are right in first person | The world model has no `BodyBone`: override `WorldBodyFrame` |
| Tracers start in the wrong place | `BarrelMountPos` |
| No empty cases | `EjectPos` is not set |
| No firing animation | That is normal without `HipFireAnimation` and `AimFireAnimation` |
| The magazine loses its shape | Its bodygroup is called `magazine`, see [bodygroups](#magazine-and-other-bodygroups) |
| The scope shows plain glass | Its glass does not use `scw/materials/lens/rt.vmat` |
| The scope's picture is sideways | `LensUv` |
| The gun is silent a few metres away | Its `.sound` has no [falloff curve](#a-sound-file-that-can-be-heard) |
| Two parts cannot go on together | They share a [slot](#slots) |
| Your cartridge is not on the Ammunition page | [The prefab's name and folder](#your-own-cartridge-and-its-ammo-box) |
| Other players see no models | The addon is not published |
| Pictures or scripts are missing after publishing | They are not listed under [Resources](#project-settings) |
