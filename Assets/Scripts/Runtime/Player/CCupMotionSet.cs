using System;
using UnityEngine;

[PreferBinarySerialization]
public class CCupMotionSet : ScriptableObject
{
    [Serializable]
    public struct SFrame
    {
        public Vector3 position;
        public Quaternion rotation;
        public Vector3 hips;
        public float travel;
        public float turn;
        public Vector3 cup;
        public float transfer;
    }

    [Serializable]
    public class CClip
    {
        public float duration;
        public SFrame[] frames;
        public Quaternion[] rotations;

        /// <summary>지정한 시각의 뼈 자세를 적용하고 수달과 컵의 이동량을 반환한다.</summary>
        public SFrame Sample(float time, Transform[] bones, float influence = 1f)
        {
            float frame = Mathf.Clamp01(time / duration) * (frames.Length - 1);
            int index = Mathf.Min((int)frame, frames.Length - 2);
            float weight = frame - index;
            int first = index * bones.Length;

            for (int i = 0; i < bones.Length; i++)
            {
                Quaternion from = rotations[first + i];
                Quaternion to = rotations[first + bones.Length + i];
                Quaternion rotation = Quaternion.SlerpUnclamped(from, to, weight);
                bones[i].localRotation = influence >= 1f
                    ? rotation
                    : Quaternion.SlerpUnclamped(bones[i].localRotation, rotation, influence);
            }

            SFrame a = frames[index];
            SFrame b = frames[index + 1];
            Vector3 hips = Vector3.LerpUnclamped(a.hips, b.hips, weight);
            bones[0].localPosition = Vector3.LerpUnclamped(bones[0].localPosition, hips, influence);

            return new SFrame
            {
                position = Vector3.LerpUnclamped(a.position, b.position, weight),
                rotation = Quaternion.SlerpUnclamped(a.rotation, b.rotation, weight),
                travel = Mathf.LerpUnclamped(a.travel, b.travel, weight),
                turn = Mathf.LerpUnclamped(a.turn, b.turn, weight),
                cup = Vector3.LerpUnclamped(a.cup, b.cup, weight),
                transfer = Mathf.LerpUnclamped(a.transfer, b.transfer, weight)
            };
        }
    }

    [Serializable]
    public struct SApproach
    {
        public CClip left;
        public CClip right;
        public CClip nearLeft;
        public CClip nearRight;
    }

    [Serializable]
    public class CShot
    {
        public float windup;
        public float contact;
        public CClip strike;
        public SApproach[] approaches;
        public AnimationCurve blink;
        public Mesh trail;
    }

    [SerializeField, HideInInspector] private CShot[] _shots;
    [SerializeField, HideInInspector] private CClip[] _serves;
    [SerializeField, HideInInspector] private SApproach[] _lateApproaches;
    [SerializeField, HideInInspector] private CClip _wait;
    [SerializeField, Min(0.01f)] private float _placeTime = 0.52f;
    [SerializeField, Min(0.01f)] private float _strideDistance = 0.92f;
    [SerializeField] private float _railInset = 0.048f;
    [SerializeField] private Material _trailMaterial;

    public Material TrailMaterial => _trailMaterial;
    public float StrideDistance => _strideDistance;
    public float RailInset => _railInset;
    public SApproach[] LateApproaches => _lateApproaches;
    public CClip Wait => _wait;
    public CShot[] Shots => _shots;
    public CClip[] Serves => _serves;
    public float PlaceTime => _placeTime;
}
