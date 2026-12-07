// Replays offline PMX hair and cloth simulation after humanoid animation, without runtime rigid bodies.
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace MmdStudio
{
    [DefaultExecutionOrder(100)]
    public class BakedSecondaryMotion : MonoBehaviour
    {
        public TextAsset cache;
        public Animator animator;
        Transform[] bones;
        Vector3[] positions;
        Quaternion[] rotations;
        int frames;
        float fps;
        bool capturing;
        // The realtime owner also blocks explicit Apply calls while it controls secondary bones.
        public bool Suspended { get; set; }
        public int BoneCount => bones == null ? 0 : bones.Length;
        public int FrameCount => frames;
        public string[] BoneNames => bones.Select(b => b.name).ToArray();

        void Awake()
        {
            Load();
            capturing = Environment.GetCommandLineArgs().Contains("--capture");
            if (Environment.GetCommandLineArgs().Contains("--no-physics")) enabled = false;
        }

        // Bone names identify the existing mesh skeleton; cached values never replace the humanoid clip.
        public void Load()
        {
            if (bones != null) return;
            var hierarchy = animator.GetComponentsInChildren<Transform>().ToDictionary(t => t.name);
            using (var reader = new BinaryReader(new MemoryStream(cache.bytes), Encoding.UTF8))
            {
                if (reader.ReadUInt32() != 0x50444D4D || reader.ReadInt32() != 1) throw new InvalidDataException("Unsupported PMX physics cache");
                fps = reader.ReadSingle();
                frames = reader.ReadInt32();
                bones = new Transform[reader.ReadInt32()];
                for (int i = 0; i < bones.Length; i++) bones[i] = hierarchy[Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()))];
                positions = new Vector3[frames * bones.Length];
                rotations = new Quaternion[positions.Length];
                for (int i = 0; i < positions.Length; i++)
                {
                    positions[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    rotations[i] = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                }
                if (reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException("Unexpected PMX physics cache length");
            }
        }

        void LateUpdate()
        {
            // Capture supplies exact frame times explicitly; Animator state time can be undefined during startup.
            if (capturing || !animator.isInitialized) return;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            float time = state.normalizedTime * state.length;
            if (!float.IsNaN(time) && !float.IsInfinity(time)) Apply(time);
        }

        // Interpolate ordinary playback, while capture samples the exact baked frame times.
        public void Apply(float time)
        {
            if (Suspended) return;
            Load();
            float sample = Mathf.Clamp(time * fps, 0, frames - 1);
            int first = Mathf.FloorToInt(sample), second = Mathf.Min(first + 1, frames - 1);
            float fraction = sample - first;
            for (int i = 0; i < bones.Length; i++)
            {
                int a = first * bones.Length + i, b = second * bones.Length + i;
                bones[i].SetLocalPositionAndRotation(Vector3.LerpUnclamped(positions[a], positions[b], fraction), Quaternion.SlerpUnclamped(rotations[a], rotations[b], fraction));
            }
        }
    }
}
