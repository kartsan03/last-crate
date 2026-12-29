using UnityEngine;

namespace LastCrate
{
    internal enum Cue { Select, Detent, Blocked, Reject, Turn, Clear }

    internal sealed class ProceduralAudio
    {
        const int Rate = 44100;
        const float Tau = 2 * Mathf.PI;
        readonly AudioSource source;
        readonly AudioClip[] clips = new AudioClip[6];
        AudioListener listener;

        public ProceduralAudio(GameObject owner)
        {
            source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
        }

        public void Play(Cue cue)
        {
            if (!source || !source.isActiveAndEnabled || source.mute || source.volume <= 0 ||
                AudioListener.pause || AudioListener.volume <= 0) return;
            if (!listener || !listener.isActiveAndEnabled)
                listener = Object.FindAnyObjectByType<AudioListener>();
            if (!listener || !listener.isActiveAndEnabled) return;
            int i = (int)cue;
            if (!clips[i]) clips[i] = MakeClip(cue);
            if (clips[i]) source.PlayOneShot(clips[i]);
        }

        public void Dispose()
        {
            if (source)
            {
                source.Stop();
                Object.Destroy(source);
            }
            foreach (var clip in clips)
                if (clip) Object.Destroy(clip);
        }

        static float Tap(float t, float hz, float decay)
        {
            if (t <= 0) return 0;
            float phase = Tau*hz*t;
            return Mathf.Min(t*700, 1)*Mathf.Exp(-decay*t)*
                (Mathf.Sin(phase) + .32f*Mathf.Sin(phase*2.37f));
        }

        static AudioClip MakeClip(Cue cue)
        {
            float duration = cue switch
            {
                Cue.Select => .055f,
                Cue.Detent => .105f,
                Cue.Blocked => .16f,
                Cue.Reject => .155f,
                Cue.Turn => .24f,
                _ => .62f
            };
            var pcm = new float[Mathf.RoundToInt(duration*Rate)];
            var noise = new System.Random(37);
            float air = 0;
            for (int i = 0; i < pcm.Length; i++)
            {
                float t = (float)i/Rate;
                float sample;
                switch (cue)
                {
                    case Cue.Select:
                        sample = .11f*Tap(t, 1180, 100);
                        break;
                    case Cue.Detent:
                        sample = .12f*Tap(t, 420, 53) + .10f*Tap(t-.022f, 890, 82);
                        break;
                    case Cue.Blocked:
                        sample = .22f*Tap(t, 146, 31) + .09f*Tap(t, 370, 70);
                        break;
                    case Cue.Reject:
                        sample = .13f*(Tap(t, 960, 88) + Tap(t-.078f, 740, 88));
                        break;
                    case Cue.Turn:
                        float swell = Mathf.Sin(Mathf.PI*t/duration);
                        air += (.045f+.14f*swell)*((float)noise.NextDouble()*2-1-air);
                        sample = .19f*air*swell*swell;
                        break;
                    default:
                        float phase = Tau*523.25f*t;
                        sample = .14f*Mathf.Min(t*80, 1)*Mathf.Exp(-7*t)*
                            (Mathf.Sin(phase) + .38f*Mathf.Sin(phase*2) + .16f*Mathf.Sin(phase*3));
                        break;
                }
                pcm[i] = sample*Mathf.Min(1, (pcm.Length-1-i)/(Rate*.008f));
            }

            var clip = AudioClip.Create(cue.ToString(), pcm.Length, 1, Rate, false);
            if (clip && clip.SetData(pcm, 0)) return clip;
            if (clip) Object.Destroy(clip);
            return null;
        }
    }
}
