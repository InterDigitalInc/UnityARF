//
// Copyright (c) 2010-2025, InterDigital
// All rights reserved.
// See LICENSE under the root folder.
//
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Interdigital {
namespace Arf {

public class ArfAvatar : MonoBehaviour
{
    public string id;
    public double age;
    public string gender;
    private bool transposeTransforms = true;
    private readonly Dictionary<long, int[]> boneIndicesBySkeleton = new Dictionary<long, int[]>();

    public Dictionary<string, AnimationFramework> faceAnimations = new Dictionary<string, AnimationFramework>();
    public Dictionary<string, AnimationMapper> faceMappers = new Dictionary<string, AnimationMapper>();
    public Dictionary<string, AnimationFramework> bodyAnimations = new Dictionary<string, AnimationFramework>();
    public Dictionary<string, AnimationMapper> bodyMappers = new Dictionary<string, AnimationMapper>();

    public AnimationComponents animationComponents;

    public string[] faceURNs = new string[0];
    public string[] bodyURNs = new string[0];

    public void Init(Arf arf)
    {
        Identity identity = arf.identity;        
        name = identity.name;
        id = identity.id;
        age = identity.age;
        gender = identity.gender;

        Preamble preamble = arf.preamble;
        SupportedAnimations supportedAnimations = preamble.supportedAnimations;
        if (supportedAnimations.HasFace()) {
            faceURNs = supportedAnimations.face;
        }
        if (supportedAnimations.HasBody()) {
            bodyURNs = supportedAnimations.body;
        }
    }

    /// <summary>
    /// Create native objects (mappers, components, ...)
    /// </summary>
    /// <param name="arf"></param>
    public void InitNative(Arf arf)
    {
        Preamble preamble = arf.preamble;
        SupportedAnimations supportedAnimations = preamble.supportedAnimations;
        if (supportedAnimations.HasFace()) 
        {
            foreach (string urn in supportedAnimations.face)
            { 
                try 
                {
                    AnimationFramework framework;
                    if (AnimationFramework.Knows(urn)) {
                        framework = AnimationFramework.Create(urn);
                    }
                    else {
                        framework = AnimationFramework.TryCreate(arf, "ANIMATION_FACE", urn);    
                        if (framework == null) {
                            throw new Exception("Unknown framework and unable to build it from assets");
                        }
                    }
                    faceAnimations[urn] = framework;
                    faceMappers[urn] = new AnimationMapper(arf, framework);
                }
                catch(Exception ex) {
                    Debug.LogWarning($"Face animation framework {urn} is ignored because it is not supported (error: {ex})");
                }
            }
        }
        if (supportedAnimations.HasBody()) 
        {
            foreach (string urn in supportedAnimations.body)
            { 
                try 
                {
                    AnimationFramework framework;
                    if (AnimationFramework.Knows(urn)) {
                        framework = AnimationFramework.Create(urn);
                    }
                    else {
                        framework = AnimationFramework.TryCreate(arf, "ANIMATION_BODY", urn);    
                        if (framework == null) {
                            throw new Exception("Unknown framework and unable to build it from assets");
                        }
                    }
                    bodyAnimations[urn] = framework;
                    bodyMappers[urn] = new AnimationMapper(arf, framework);
                }
                catch(Exception ex) {
                    Debug.LogWarning($"Body animation framework {urn} is ignored because it is not supported (error: {ex})");
                }
            }
        }

        animationComponents = new AnimationComponents(arf);
        boneIndicesBySkeleton.Clear();
        if (arf.components.HasSkeletons())
        {
            foreach (var skeleton in arf.components.skeletons)
            {
                var joints = skeleton.joints;
                var boneIndexByJointId = new Dictionary<long, int>();
                long nextImplicitId = 1;
                for (int boneIndex = 0; boneIndex < joints.Count; boneIndex++)
                {
                    var joint = joints[boneIndex];
                    long jointId = joint.HasId() ? joint.id : nextImplicitId++;
                    boneIndexByJointId[jointId] = boneIndex;
                }

                // Native matrices follow joint IDs; Unity's bone array follows the skin's joint list.
                boneIndicesBySkeleton[skeleton.id] = animationComponents.GetJointIds(skeleton.id)
                    .Select(jointId => boneIndexByJointId[jointId]).ToArray();
            }
        }
    }

    public void UpdateGameObjects(bool convertAxis = true)
    {
        UpdateGameObjects(gameObject, convertAxis);
    }

    public void UpdateGameObjects(GameObject gameObject, bool convertAxis = true) 
    {
        if (gameObject.TryGetComponent(out ArfComponent component))
        {
            if (gameObject.TryGetComponent(out SkinnedMeshRenderer renderer))
            {
                if (component.blendshapeSet >= 0) 
                { 
                    long blendshapeSet = component.blendshapeSet;
                    float[] weights = animationComponents.GetBlendshapeWeights(blendshapeSet);
                    for (int i = 0; i < weights.Length; i++) {
                        renderer.SetBlendShapeWeight(i, weights[i]);
                    }
                }
                if (component.skeleton >= 0) 
                { 
                    long skeleton = component.skeleton;        
                    long jointCount = animationComponents.GetJointCount(skeleton);
                    float[] transforms = animationComponents.GetJointTransforms(skeleton);
                    Transform[] bones = renderer.bones;
                    boneIndicesBySkeleton.TryGetValue(skeleton, out int[] boneIndices);

                    //Debug.Log($"skeleton = {skeleton}, {jointCount}");
                    //Debug.Log(string.Join(", ", transforms));
                    //Debug.Log(string.Join(", ", transforms.Skip(16).Take(16)));
                    //Debug.Log(string.Join(", ", transforms.Skip(16*39).Take(16)));
                    for (int i = 0; i < jointCount; i++) {
                        Matrix4x4 mat = UnityConvert.ToMatrix4x4(transforms, i * 16, convertAxis);
                        if (transposeTransforms) {
                            mat = mat.transpose;
                        }
                        int boneIndex = boneIndices == null ? i : boneIndices[i];
                        UnityConvert.SetLocalTransform(bones[boneIndex], mat);
                    }
                }
            }
        }
        
        foreach (Transform child in gameObject.transform)
        {
            UpdateGameObjects(child.gameObject, convertAxis);
        }
    }
};

}
}
