using System.Collections;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using BringBackConcussion.Audio;
using BringBackConcussion.Emf;
using BringBackConcussion.Patches;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace BringBackConcussion
{
    [BepInPlugin("com.harmonyzt.BringBackConcussion", "Bring Back Concussion", "2.0.0")]
    [BepInDependency(EmfSupport.FrameworkGuid, BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BasePlugin
    {
        public static ManualLogSource LOGSource;
        internal static new readonly ManualLogSource Log = BepInEx.Logging.Logger.CreateLogSource("BringBackConcussion");
        internal static Plugin Instance;
        public Runner Runner;

        // Config
        internal static ConfigEntry<float> ConcussionStrength;
        internal static ConfigEntry<int> ConcussionDuration;
        internal static ConfigEntry<bool> TinnitusEffect;
        internal static ConfigEntry<bool> EnableHSSound;
        internal static ConfigEntry<bool> IgnoreTinnitusEquipmentChecks;
        internal static ConfigEntry<bool> EnablePanic;
        internal static ConfigEntry<float> PanicStressResistanceXp;

        // Explosion proximity
        internal static ConfigEntry<bool> ExplosionConcussion;
        internal static ConfigEntry<float> ExplosionEffectRadius;
        internal static ConfigEntry<bool> ExplosionSoundCutoff;
        internal static ConfigEntry<float> ExplosionSoundFadeTime;
        internal static ConfigEntry<float> HearingLossDuration;
        internal static ConfigEntry<float> MuffleLevel;
        internal static ConfigEntry<bool> HeadshotSoundMuffle;
        internal static ConfigEntry<float> HeadshotMuffleStrength;

        // Gunshot hearing damage
        internal static ConfigEntry<bool> GunshotSoundMuffle;
        internal static ConfigEntry<float> GunshotMufflePerShot;
        internal static ConfigEntry<float> GunshotMuffleRecovery;
        internal static ConfigEntry<float> GunshotHearingRadius;
        internal static ConfigEntry<float> GunshotOutdoorMultiplier;
        internal static ConfigEntry<float> GunshotIndoorMultiplier;
        internal static ConfigEntry<float> GunshotProtectionMultiplier;
        internal static ConfigEntry<float> GunshotOwnShotMultiplier;
        internal static ConfigEntry<float> GunshotSilencedMultiplier;
        internal static ConfigEntry<bool> GunshotCaliberScaling;
        internal static ConfigEntry<float> CaliberEnergyReference;
        internal static ConfigEntry<float> CaliberEnergyPower;
        internal static ConfigEntry<float> CaliberMinMultiplier;
        internal static ConfigEntry<float> CaliberMaxMultiplier;
        internal static ConfigEntry<float> GunshotTinnitusThreshold;
        internal static ConfigEntry<float> GunshotTinnitusDurationPerShot;
        internal static ConfigEntry<float> GunshotTinnitusMaxDuration;
        internal static ConfigEntry<float> GunshotTinnitusVolume;
        internal static ConfigEntry<float> RingStartMuffle;
        internal static ConfigEntry<float> RingRampSeconds;
        internal static ConfigEntry<float> RingFadeInSeconds;
        internal static ConfigEntry<float> RingFadeOutSeconds;

        // Gunshot feedback (require EMF)
        internal static ConfigEntry<bool> GunshotVignette;
        internal static ConfigEntry<float> GunshotVignetteStrength;
        internal static ConfigEntry<bool> GunshotBlur;
        internal static ConfigEntry<float> GunshotBlurStrength;
        internal static ConfigEntry<float> GunshotBlurSize;

        // Misc
        internal static ConfigEntry<bool> MiscPickRandomSound;
        internal static ConfigEntry<bool> MiscGrenadeStun;
        internal static ConfigEntry<bool> VerboseLogging;

        // Frag grenades and headshots
        internal static ConfigEntry<bool> MiscGrenadeBlind;
        internal static ConfigEntry<bool> MiscMitigateGrenadeFlashTinnitus;
        internal static ConfigEntry<float> MiscBlindnessStrengthEffect;
        internal static ConfigEntry<bool> MiscHeadshotBlind;
        internal static ConfigEntry<float> MiscHeadshotStrengthEffect;

        public override void Load()
        {
            Instance = this;

            // Make ourselves a Mono runner
            if (!ClassInjector.IsTypeRegisteredInIl2Cpp<Runner>())
            {
                ClassInjector.RegisterTypeInIl2Cpp<Runner>();
            }

            Runner = AddComponent<Runner>();

            // Configuration - Main
            ConcussionStrength = Config.Bind("General", "Concussion Strength", 0.85f,
                new ConfigDescription("Determines the strength of concussion effect", new AcceptableValueRange<float>(0.3f, 1.0f)));
            ConcussionDuration = Config.Bind("General", "Concussion Duration", 10,
                new ConfigDescription("Determines how long the concussion lasts in seconds", new AcceptableValueRange<int>(1, 120)));
            TinnitusEffect = Config.Bind("General", "Tinnitus Effect", false,
                new ConfigDescription(
                    "Enable/Disable tinnitus effect (tinnitus only occurs if no headset is equipped). To suppress tinnitus while flashed, keep Always Mitigate Tinnitus Effect checked"));
            EnablePanic = Config.Bind("General", "Panic", true, new ConfigDescription("Enable/Disable the chance of your character to panic under certain scenarios"));
            IgnoreTinnitusEquipmentChecks = Config.Bind("Misc", "Ignore Tinnitus Equipment Checks", true,
                new ConfigDescription("If enabled, tinnitus will play even if you have headset equipped. Overrides Tinnitus Effect setting when enabled."));
            ExplosionConcussion = Config.Bind("General", "Concussion From Nearby Explosions", true,
                new ConfigDescription(
                    "Apply concussion, tinnitus and panic mechanics when an explosion happens near you, even if no fragments hit you. Radius is limited by Explosion Effect Radius"));
            ExplosionEffectRadius = Config.Bind("General", "Explosion Effect Radius", 7f,
                new ConfigDescription(
                    "How close (in meters) an explosion must be to trigger the mod's concussion/tinnitus/sound cutoff effects. Overrides the grenade's own default explosion radius (not the damage itself)",
                    new AcceptableValueRange<float>(1f, 50f)));
            PanicStressResistanceXp = Config.Bind("General", "Panic Stress Resistance XP", 0.25f,
                new ConfigDescription("Base Stress Resistance XP per new panic effect. Set to 0 to disable.", new AcceptableValueRange<float>(0f, 10f)));

            // Audio
            EnableHSSound = Config.Bind("Audio", "Enable Death Headshot Sound", true,
                new ConfigDescription("Enable/Disable visor/helmet hit sound effect upon death from headshot"));
            MiscPickRandomSound = Config.Bind("Audio", "Use More Random Helmet Hit Sounds", true,
                new ConfigDescription("If disabled, will not use random range for sounds to pick and just use one sound"));
            ExplosionSoundCutoff = Config.Bind("Audio", "Cut Off Sound On Explosion", true,
                new ConfigDescription(
                    "Muffle world sound when an explosion happens nearby. The closer the explosion, the deeper the muffling, and it lingers like hearing loss before clearing up. Tinnitus keeps its normal volume"));
            ExplosionSoundFadeTime = Config.Bind("Audio", "Explosion Sound Fade In Time", 6f,
                new ConfigDescription("Determines how many seconds the sound takes to clear up at the very end of the hearing loss", new AcceptableValueRange<float>(1f, 15f)));
            MuffleLevel = Config.Bind("Audio", "Muffle Level", 1.2f,
                new ConfigDescription("How muffled sound gets after explosions and head hits.", new AcceptableValueRange<float>(0.25f, 1.8f)));
            HeadshotSoundMuffle = Config.Bind("Audio", "Muffle Sound On Head Hit", true,
                new ConfigDescription("Muffle sound the same way as a nearby explosion. Needs Cut Off Sound On Explosion enabled"));
            HeadshotMuffleStrength = Config.Bind("Audio", "Head Hit Muffle Strength", 0.7f,
                new ConfigDescription("How hard a head hit muffles sound. 1 is point blank.", new AcceptableValueRange<float>(0.1f, 1f)));
            HearingLossDuration = Config.Bind("Audio", "Hearing Loss Duration", 30f,
                new ConfigDescription("How many seconds sound stays muffled after shock. Shorter for farther explosions", new AcceptableValueRange<float>(5f, 180f)));

            // Gunshots
            GunshotSoundMuffle = Config.Bind("Audio", "Gunshots Damage Hearing", true,
                new ConfigDescription(
                    "Every gunshot (yours or nearby) slowly builds up muffling. Without headphones, repeative shots can also bring noise that grows and lasts longer with each shot"));
            GunshotMuffleRecovery = Config.Bind("Audio", "Gunshot Muffle Recovery Per Second", 0.006f,
                new ConfigDescription("How much built-up gunshot muffling clears up per second", new AcceptableValueRange<float>(0f, 0.2f)));
            GunshotHearingRadius = Config.Bind("Audio", "Gunshot Hearing Radius", 5f,
                new ConfigDescription("Gunshots from other players or bots farther away than this (in meters) do not add muffling", new AcceptableValueRange<float>(1f, 150f)));
            GunshotOutdoorMultiplier = Config.Bind("Audio", "Gunshot Outdoor Multiplier", 1f,
                new ConfigDescription("Gunshot muffling multiplier while you are outside", new AcceptableValueRange<float>(0.1f, 3f)));
            GunshotIndoorMultiplier = Config.Bind("Audio", "Gunshot Indoor Multiplier", 1.5f,
                new ConfigDescription("Gunshot muffling multiplier while you are inside", new AcceptableValueRange<float>(0.1f, 3f)));
            GunshotProtectionMultiplier = Config.Bind("Audio", "Gunshot Headset Multiplier", 0.15f,
                new ConfigDescription("Gunshot hearing damage multiplier while wearing headset. 0 means a headset fully protects your ears",
                    new AcceptableValueRange<float>(0f, 1f)));
            GunshotOwnShotMultiplier = Config.Bind("Audio", "Own Shot Multiplier", 1.3f,
                new ConfigDescription("Extra gunshot muffling multiplier for your own shots", new AcceptableValueRange<float>(0.1f, 5f)));
            GunshotSilencedMultiplier = Config.Bind("Audio", "Gunshot Silenced Multiplier", 0.35f,
                new ConfigDescription("Gunshot muffling multiplier for suppressed weapons", new AcceptableValueRange<float>(0f, 1f)));
            GunshotTinnitusThreshold = Config.Bind("Audio", "Gunshot Noise Threshold", 0.3f,
                new ConfigDescription("Gunshot muffling level where the Hearing loss appears.", new AcceptableValueRange<float>(0.05f, 1f)));
            GunshotTinnitusDurationPerShot = Config.Bind("Audio", "Gunshot Noise Per Shot", 4f,
                new ConfigDescription("Seconds added to gunshot tinnitus for every shot past the Ring Start Muffle Level. The noise volume grows with it",
                    new AcceptableValueRange<float>(0.5f, 30f)));
            GunshotTinnitusMaxDuration = Config.Bind("Audio", "Gunshot Noise Max Duration", 60f,
                new ConfigDescription("Maximum noise duration in seconds", new AcceptableValueRange<float>(5f, 300f)));
            GunshotTinnitusVolume = Config.Bind("Audio", "Gunshot Noise Volume", 0.03f, new ConfigDescription("Volume of the noise", new AcceptableValueRange<float>(0f, 1f)));

            // Hearing Damage
            GunshotMufflePerShot = Config.Bind("Hearing Damage", "Muffle Per Shot", 0.010f,
                new ConfigDescription(
                    "How much muffling a shot adds at point blank with no ear protection, before caliber, environment and protection multipliers. 1 is fully muffled",
                    new AcceptableValueRange<float>(0.001f, 0.25f)));
            GunshotCaliberScaling = Config.Bind("Hearing Damage", "Caliber Scaling", true,
                new ConfigDescription("On: a .50 cal hurts more than a 9mm. Off: every shot muffs your hearing the same."));
            CaliberEnergyReference = Config.Bind("Hearing Damage", "Caliber Reference Energy", 1000f,
                new ConfigDescription("A round with this much muzzle speed counts as 1x. Lower it to make weaker guns louder.", new AcceptableValueRange<float>(50f, 50000f)));
            CaliberEnergyPower = Config.Bind("Hearing Damage", "Caliber Energy Power", 0.5f,
                new ConfigDescription(
                    "0.5: a round with 4x (for example) the energy hits only 2x as hard. 1.0: 4x energy = 4x as hard. Lower to bring all guns closer together, higher to make big guns feel much worse.",
                    new AcceptableValueRange<float>(0.1f, 2f)));
            CaliberMinMultiplier = Config.Bind("Hearing Damage", "Caliber Min Multiplier", 0.25f,
                new ConfigDescription("The quietest a shot can ever be. 0.25 means even a tiny round still counts as at least 25% of normal.",
                    new AcceptableValueRange<float>(0f, 5f)));
            CaliberMaxMultiplier = Config.Bind("Hearing Damage", "Caliber Max Multiplier", 4f,
                new ConfigDescription("The loudest a shot can ever be. 4 means even a giant round counts as at most 4x normal, so one shot can't instantly max you out.",
                    new AcceptableValueRange<float>(0f, 20f)));
            GunshotVignette = Config.Bind("Hearing Damage", "Gunshot Vignette", true,
                new ConfigDescription("Darken the screen edges as gunshot muffling builds up. Requires Effects Manager Framework 1.3 or newer."));
            GunshotVignetteStrength = Config.Bind("Hearing Damage", "Gunshot Vignette Strength", 0.75f,
                new ConfigDescription("Maximum darkness of the gunshot vignette.", new AcceptableValueRange<float>(0f, 1f)));
            GunshotBlur = Config.Bind("Hearing Damage", "Gunshot Blur", true,
                new ConfigDescription("Blur the screen edges as gunshot muffling builds up. Requires Effects Manager Framework 1.3 or newer."));
            GunshotBlurStrength = Config.Bind("Hearing Damage", "Gunshot Blur Strength", 1f,
                new ConfigDescription("Maximum opacity of the gunshot edge blur.", new AcceptableValueRange<float>(0f, 1f)));
            GunshotBlurSize = Config.Bind("Hearing Damage", "Gunshot Blur Size", 1f,
                new ConfigDescription("Blur radius. 0 is a light blur, 1 is a strong blur.", new AcceptableValueRange<float>(0f, 1f)));
            RingStartMuffle = Config.Bind("Hearing Damage", "Noise Start at Muffle Level", 0.990f,
                new ConfigDescription("Gunshot muffling level needed before shots add to the Ear damage. Near 1 means do when fully muffled",
                    new AcceptableValueRange<float>(0.05f, 1f)));
            RingRampSeconds = Config.Bind("Hearing Damage", "Noise Ramp Seconds", 24f,
                new ConfigDescription("Time needed for the noise to reach full volume. Higher means the noise grows more slowly with each shot",
                    new AcceptableValueRange<float>(1f, 120f)));
            RingFadeInSeconds = Config.Bind("Hearing Damage", "Noise Fade In Seconds", 5.5f,
                new ConfigDescription("How long the noise takes to the louder level", new AcceptableValueRange<float>(0.1f, 15f)));
            RingFadeOutSeconds = Config.Bind("Hearing Damage", "Noise Fade Out Seconds", 10f,
                new ConfigDescription("How long the noise takes to fade down once it starts going away", new AcceptableValueRange<float>(0.1f, 120f)));

            // Misc
            MiscGrenadeStun = Config.Bind("Misc", "Frag Grenades Always Concuss", true,
                new ConfigDescription("Enable/Disable concussion by frag grenades. If disabled, will only use default BSG's logic for concussion from frag grenades"));
            MiscGrenadeBlind = Config.Bind("Misc", "Frag Grenades Blinds You", false, new ConfigDescription("Enable/Disable blindness by frag grenades"));
            MiscBlindnessStrengthEffect = Config.Bind("Misc", "Frag Grenade Blindness Strength", 0.75f,
                new ConfigDescription("Enable/Disable strength of the blindness (very sensitive!)", new AcceptableValueRange<float>(0.1f, 2.0f)));
            MiscHeadshotBlind = Config.Bind("Misc", "Headshots Blinds You", false, new ConfigDescription("Enable/Disable blindness by headshots"));
            MiscHeadshotStrengthEffect = Config.Bind("Misc", "Headshot Blindness Strength", 0.85f,
                new ConfigDescription("Enable/Disable strength of the blindness upon receiving headshot (very sensitive!)", new AcceptableValueRange<float>(0.1f, 1.5f)));
            MiscMitigateGrenadeFlashTinnitus = Config.Bind("Misc", "Always Mitigate Tinnitus Effect", false,
                new ConfigDescription("If enabled, tinnitus will not play while (or at all times) you are flashed and concussed at the same time"));
            VerboseLogging = Config.Bind("Misc", "Verbose Logging", false,
                new ConfigDescription("Log headshot/explosion contusion events and suppression. Useful for reporting stuff to the dev. Leave disabled for normal play"));

            // save the Logger to variable so we can use it elsewhere in the project
            LOGSource = Log;

            // Custom effects, only if Effects Manager Framework is installed
            EmfSupport.Init();

            // Enable patches
            new ConcussionPatch().Enable();
            new OnDiedPatch().Enable();
            new OnTinnitusPatch().Enable();
            new ExplosionProximityPatch().Enable();
            new GunshotSoundCutoffPatch().Enable();
            new ExplosionScopePatch().Enable();
            new VanillaExplosionConcussionPatch().Enable();

            BrownianNoise.Preload();

            LOGSource.LogInfo("Bring Back Concussion is loaded!");
        }

        internal static Coroutine StartCoroutine(IEnumerator routine)
        {
            return Instance?.Runner?.StartCoroutine(routine);
        }

        internal static void StopCoroutine(Coroutine routine)
        {
            if (routine != null)
            {
                Instance?.Runner?.StopCoroutine(routine);
            }
        }
    }

    public class Runner : MonoBehaviour
    {
        private void Update()
        {
            HearingMixer.Tick();
        }
    }
}
