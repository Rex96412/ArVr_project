using UnityEngine;

namespace PixelSurvival
{
    sealed class BackgroundMusic
    {
        const string VolumePreference = "pixel-survival.bgm-volume";
        const float DefaultVolume = .7f;
        const float OpeningVolume = .28f;
        const float AftermathVolume = .18f;
        const float BossVolume = .24f;
        const float EntryFade = .15f;
        const float BossFade = .8f;
        const float NormalDelay = .4f;
        const float NormalFade = 1f;

        readonly AudioSource opening;
        readonly AudioSource boss;
        readonly AudioSource aftermath;
        AudioSource normal;
        bool shipVisible;
        bool paused;
        float normalStartVolume;
        float normalVolume;
        float transitionTime;
        float volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePreference, DefaultVolume));

        public float Volume
        {
            get => volume;
            set
            {
                float next = Mathf.Clamp01(value);
                if (Mathf.Approximately(volume, next)) return;
                volume = next;
                PlayerPrefs.SetFloat(VolumePreference, volume);
            }
        }

        float Gain => volume / DefaultVolume;

        public BackgroundMusic(GameObject owner)
        {
            opening = AddTrack(owner, "happy_adveture");
            boss = AddTrack(owner, "fight_looped");
            aftermath = AddTrack(owner, "flowerbed_fields");
            normal = opening;
        }

        static AudioSource AddTrack(GameObject owner, string resource)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0;
            source.clip = Resources.Load<AudioClip>(resource);
            return source;
        }

        public void Reset()
        {
            opening.Stop();
            boss.Stop();
            aftermath.Stop();
            normal = opening;
            shipVisible = paused = false;
            transitionTime = NormalDelay + NormalFade;
            normalVolume = OpeningVolume;
            normal.volume = normalVolume * Gain;
        }

        public void Update(ScreenState state, bool showShip, bool enabled, float dt)
        {
            opening.mute = boss.mute = aftermath.mute = !enabled;
            if (state == ScreenState.Paused)
            {
                if (paused) return;
                normal.Pause();
                boss.Pause();
                paused = true;
                return;
            }
            if (state != ScreenState.Playing)
            {
                Reset();
                return;
            }
            if (paused)
            {
                normal.UnPause();
                boss.UnPause();
                paused = false;
            }

            if (showShip != shipVisible)
            {
                shipVisible = showShip;
                transitionTime = 0;
                if (shipVisible)
                {
                    normalStartVolume = normalVolume;
                    boss.Play();
                }
                else
                {
                    opening.Stop();
                    normal = aftermath;
                }
            }
            else
            {
                transitionTime += dt;
            }

            if (shipVisible)
            {
                normalVolume = Mathf.Lerp(normalStartVolume, 0, transitionTime / EntryFade);
                normal.volume = normalVolume * Gain;
                boss.volume = BossVolume * Gain;
                if (transitionTime >= EntryFade) normal.Pause();
                return;
            }

            if (boss.isPlaying)
            {
                boss.volume = Mathf.Lerp(BossVolume, 0, transitionTime / BossFade) * Gain;
                if (transitionTime >= BossFade) boss.Stop();
            }

            float targetVolume = normal == opening ? OpeningVolume : AftermathVolume;
            normalVolume = Mathf.Lerp(0, targetVolume, (transitionTime - NormalDelay) / NormalFade);
            normal.volume = normalVolume * Gain;
            if (transitionTime >= NormalDelay && !normal.isPlaying)
            {
                normal.UnPause();
                if (!normal.isPlaying) normal.Play();
            }
        }
    }
}
