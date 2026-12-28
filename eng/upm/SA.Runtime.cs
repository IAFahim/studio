using System.Collections;
using NUnit.Framework;
using SA;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class MotionTests
{
    static BlobAssetReference<Clip> Motion()
    {
        using var builder = new BlobBuilder(Allocator.Temp);
        ref var motion = ref builder.ConstructRoot<Clip>();
        motion.Duration = 1f;
        motion.FrameCount = 2;
        var keys = builder.Allocate(ref motion.Samples, 2);
        keys[0] = BonePose.Identity;
        keys[1] = BonePose.Identity;
        keys[1].Position = new float3(1, 0, 0);
        return builder.CreateBlobAssetReference<Clip>(Allocator.Persistent);
    }

    static BlobAssetReference<RigBlob> SingleBoneRig()
    {
        using var builder = new BlobBuilder(Allocator.Temp);
        ref var rig = ref builder.ConstructRoot<RigBlob>();
        builder.Allocate(ref rig.Bones, 1);
        return builder.CreateBlobAssetReference<RigBlob>(Allocator.Persistent);
    }

    static Vector3 Sample(BlobAssetReference<RigBlob> rig, ClipAsset[] clips, ClipState state)
    {
        return (Vector3)Evaluation.Sample(ref rig.Value, clips, state, 0).Position;
    }

    [UnityTest]
    public IEnumerator ArmMoves()
    {
        using var clip = Motion();
        var clips = new[] { new ClipAsset { Value = clip } };
        var state = new ClipState { Clip = Names.ClipAt(clips, 0), Wrap = Wrap.Clamp };
        using var rig = SingleBoneRig();
        var actor = new GameObject("Actor");
        try
        {
            var hand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hand.transform.SetParent(actor.transform, false);
            hand.transform.localPosition = Sample(rig, clips, state);
            Assert.AreEqual(0f, hand.transform.localPosition.x);
            yield return null;
            state.Phase = 0.5f;
            hand.transform.localPosition = Sample(rig, clips, state);
            Assert.AreEqual(0.5f, hand.transform.localPosition.x, 0.0001f);
        }
        finally
        {
            Object.Destroy(actor);
        }
    }
}
