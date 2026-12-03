//
// Copyright (c) 2010-2025, InterDigital
// All rights reserved.
// See LICENSE under the root folder.
//
using Interdigital.Arf;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Interdigital {
namespace Gltf2 {

public class GltfParser
{
    public static GltfParser Load(string filePath, AssetCache cache = null) {
        Gltf gltf = Gltf.Load(filePath);
        return new GltfParser(gltf, cache);
    }

    Gltf gltf;
    AssetCache cache;

    class MeshProperty
    {
        public uint[]   indices;
    }
    Dictionary<(long,long), MeshProperty> meshProperties;
    UnityEngine.Mesh unityMesh;
    UnityEngine.Material unityMaterial;

    public GltfParser(Gltf gltf, AssetCache cache = null) { 
        this.gltf = gltf; 
        this.cache = cache;
        meshProperties = new Dictionary<(long,long), MeshProperty>();
    }

    public void Dispose()
    {
        if (gltf != null) { 
            gltf.Dispose();
            gltf = null;
        }
    }
    ~GltfParser() { Dispose(); }

    public Interdigital.Gltf2.Mesh GetFirstMesh(Node node)
    {
        return GetFirstMesh(node, Matrix4x4.identity, out _);
    }

    private Interdigital.Gltf2.Mesh GetFirstMesh(Node node, Matrix4x4 parentTransform, out Matrix4x4 meshTransform)
    {
        meshTransform = parentTransform * GetNodeTransform(node);
        if (node.HasMesh()) {
            return node.mesh;
        }
        if (node.HasChildren()) {
            foreach (Node child in node.children) {
                Interdigital.Gltf2.Mesh mesh = GetFirstMesh(child, meshTransform, out Matrix4x4 childTransform);
                if (mesh != null) {
                    meshTransform = childTransform;
                    return mesh;
                }
            }
        }
        return null;
    }

    public Interdigital.Gltf2.Mesh GetFirstMesh()
    {
        return GetFirstMesh(out _);
    }

    internal Interdigital.Gltf2.Mesh GetFirstMesh(out Matrix4x4 meshTransform)
    {
        meshTransform = Matrix4x4.identity;
        Scene scene = gltf.scene;
        if (!scene.HasNodes()) {
            return null;
        }

        foreach (Node node in scene.nodes) {
            Interdigital.Gltf2.Mesh mesh = GetFirstMesh(node, Matrix4x4.identity, out meshTransform);
            if (mesh != null) {
                return mesh;
            }
        }
        return null;
    }

    private static Matrix4x4 GetNodeTransform(Node node)
    {
        if (node.HasMatrix())
            return UnityConvert.ToMatrix4x4(node.matrix);

        return Matrix4x4.TRS(
            node.HasTranslation() ? UnityConvert.ToTranslation(node.translation) : Vector3.zero,
            node.HasRotation() ? UnityConvert.ToRotation(node.rotation) : Quaternion.identity,
            node.HasScale() ? UnityConvert.ToScale(node.scale) : Vector3.one);
    }

    public void SetRenderer(SkinnedMeshRenderer renderer, ArfParserOptions options)
    {
        Scene scene = gltf.scene;
        if (!scene.HasNodes()) {
            return;
        }
        foreach (Node node in scene.nodes) {
            SetNode(renderer, node, Matrix4x4.identity, options);
        }
    }

    public void SetNode(SkinnedMeshRenderer renderer, Interdigital.Gltf2.Node node, Matrix4x4 parentTransform, ArfParserOptions options)
    {
        Matrix4x4 meshTransform = parentTransform * GetNodeTransform(node);
        if (node.HasMesh()) {
            SetMesh(renderer, node.mesh, meshTransform, options);
        }
        if (node.HasChildren()) 
        {
            foreach (Node child in node.children) {
                SetNode(renderer, child, meshTransform, options);
            }
        }
    }

    public void SetMesh(SkinnedMeshRenderer renderer, Interdigital.Gltf2.Mesh mesh, ArfParserOptions options)
    {
        SetMesh(renderer, mesh, Matrix4x4.identity, options);
    }

    internal void SetMesh(SkinnedMeshRenderer renderer, Interdigital.Gltf2.Mesh mesh, Matrix4x4 meshTransform, ArfParserOptions options)
    {
        foreach(Primitive primitive in mesh.primitives)
        {
            if (primitive.mode == PrimitiveMode.TRIANGLES) {
                SetTriangleMesh(renderer, mesh, primitive.GetPropertyIndex(), meshTransform, options);
            }
            else if (primitive.mode == PrimitiveMode.POINTS) {
                SetPointsMesh(renderer, mesh, primitive.GetPropertyIndex(), meshTransform, options);
            }
            else {
                Debug.LogWarning("Only TRIANGLES or POINTS primitives are supported");
            }
        }
    }

    private void SetTriangleMesh(SkinnedMeshRenderer renderer, Interdigital.Gltf2.Mesh mesh, long primitiveIndex, Matrix4x4 meshTransform, ArfParserOptions options)
    {
        if (meshProperties.ContainsKey((mesh.GetPropertyIndex(), primitiveIndex))) {
            return;
        }
        var meshProperty = new MeshProperty();
        meshProperties.Add((mesh.GetPropertyIndex(), primitiveIndex), meshProperty);
        Primitive primitive = mesh.primitives[primitiveIndex];
        if (primitive.mode != PrimitiveMode.TRIANGLES) {
            Debug.LogWarning("Expect a TRIANGLES primitives");
            return;
        }
        if (unityMesh != null) {    
            Debug.LogWarning("Multiple meshes or primitives is not supported");
            return;
        }
        unityMesh = new UnityEngine.Mesh();
        if (cache != null) {
            cache.AddMesh($"{mesh.GetPropertyIndex():D4}", unityMesh);
        }
        unityMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; 

        // Vertices
        DataTree vertices = primitive.GetAttribute("POSITION").GetTensor();
        long vertexCount = vertices.GetTensorSize(0);
        float[] vertexValues = vertices.GetValues<float>();
        Vector3[] unityVertices = new Vector3[vertexCount];
        for (long vertexIndex = 0; vertexIndex < vertexCount; vertexIndex++) {
            unityVertices[vertexIndex] = meshTransform.MultiplyPoint3x4(new Vector3(
                -vertexValues[3*vertexIndex + 0],
                vertexValues[3*vertexIndex + 1],
                vertexValues[3*vertexIndex + 2]
            ));
        }
        unityMesh.vertices = unityVertices;

        // Faces
        DataTree indices = primitive.indices.GetTensor();
        long indexCount = indices.GetTensorSize(0);
        uint[] indexValues = indices.GetValues<uint>();
        meshProperty.indices = indexValues;
        int[] unityTriangles = new int[indexCount];
        bool reverseWinding = meshTransform.determinant >= 0f;
        for (long i = 0; i < indexCount / 3; i++) {
            long first = 3 * i;
            unityTriangles[first] = (int)indexValues[first + (reverseWinding ? 2 : 0)];
            unityTriangles[first + 1] = (int)indexValues[first + 1];
            unityTriangles[first + 2] = (int)indexValues[first + (reverseWinding ? 0 : 2)];
        }
        unityMesh.triangles = unityTriangles;
        unityMesh.RecalculateNormals();

        Shader shader = UnityTools.GetStandardShader();
        if (shader == null) {
            throw new Exception("Shader was not found");
        }
        unityMaterial = new UnityEngine.Material(shader);

        // Texture
        bool foundTexture = false;
        if (primitive.HasAttribute("TEXCOORD_0"))
        { 
            // Uvs
            DataTree uvs = primitive.GetAttribute("TEXCOORD_0").GetTensor();
            long uvCount = uvs.GetTensorSize(0);
            float[] uvValues = uvs.GetValues<float>();
            Vector2[] unityUvs = new Vector2[uvCount];
            for (long vertexIndex = 0; vertexIndex < uvCount; vertexIndex++) {
                unityUvs[vertexIndex] = new Vector2(
                    uvValues[2*vertexIndex + 0],
                    uvValues[2*vertexIndex + 1]
                );
            }
            unityMesh.uv = unityUvs;

            // Texture
            Interdigital.Gltf2.Material material = primitive.material;
            if (material.HasPbrMetallicRoughness())
            { 
                var pbrMetallicRoughness = material.pbrMetallicRoughness;
                if (pbrMetallicRoughness.HasBaseColorTexture()) 
                { 
                    TextureInfo baseColorTexture = pbrMetallicRoughness.baseColorTexture;
                    Interdigital.Gltf2.Texture texture = baseColorTexture.index;
                    DataTree image = texture.source.GetImage();
                    DataTree pixels = image["pixels"];
                    int width = (int)pixels.GetTensorSize(0);
                    int height = (int)pixels.GetTensorSize(1);
                    TextureFormat textureFormat;
                    int pixelFormat = (int)image["pixelFormat"].GetInteger();
                    if (pixelFormat == (int)PixelFormat.RGB) {
                        textureFormat = TextureFormat.RGB24;
                    }
                    else if (pixelFormat == (int)PixelFormat.RGBA) {
                        textureFormat = TextureFormat.RGBA32;
                    }
                    else {  
                        throw new Exception($"Invalid or unsupported pixel format {pixelFormat}");
                    }

                    Texture2D unityTexture = new Texture2D(width, height, textureFormat, false);
                    if (cache != null) {
                        cache.AddTexture($"{texture.GetPropertyIndex():D4}", unityTexture);
                    }
                    byte[] bytes = pixels.GetValues<byte>();
                    unityTexture.LoadRawTextureData(bytes);
                    unityTexture.Apply();
                    unityMaterial.mainTexture = unityTexture;

                    if (cache != null) {
                        cache.AddMaterial($"{material.GetPropertyIndex():D4}", unityMaterial);
                    }
                    foundTexture = true;
                }
            }
        }
        if (!foundTexture)
        {
            unityMaterial.color = Color.white;
        }
        if (Application.isPlaying) {
            renderer.material = unityMaterial;
        }
        else {
            renderer.sharedMaterial = unityMaterial;
        }

        renderer.sharedMesh = unityMesh;
    }

    private void SetPointsMesh(SkinnedMeshRenderer renderer, Interdigital.Gltf2.Mesh mesh, long primitiveIndex, Matrix4x4 meshTransform, ArfParserOptions options)
    {
        long meshIndex = mesh.GetPropertyIndex();
        if (meshProperties.ContainsKey((meshIndex, primitiveIndex))) {
            return;
        }
        var meshProperty = new MeshProperty();
        meshProperties.Add((meshIndex, primitiveIndex), meshProperty);
        Primitive primitive = mesh.primitives[primitiveIndex];
        if (primitive.mode != PrimitiveMode.POINTS) {
            Debug.LogWarning($"mesh {meshIndex} primitive {primitiveIndex}: Expect a POINTS primitives");
            return;
        }
        if (primitive.HasExtensions() && primitive.extensions.Has("KHR_gaussian_splatting")) {
            SetGaussianSplattingMesh(renderer, mesh, primitiveIndex, meshTransform, options);
            return;
        }
        Debug.LogWarning($"mesh {meshIndex} primitive {primitiveIndex}: POINTS primitives are not supported");
    }

    public void SetGaussianSplattingMesh(SkinnedMeshRenderer renderer, Interdigital.Gltf2.Mesh mesh, long primitiveIndex, Matrix4x4 meshTransform, ArfParserOptions options)
    {
        if (!options.loadGaussianSplatting) {
            return;
        }

        long meshIndex = mesh.GetPropertyIndex();
        var type = Type.GetType("Interdigital.Arf.MergedGaussianRenderer, UnityARF.UnitySplats");
        if (type == null) {
            Debug.LogWarning($"mesh {meshIndex} primitive {primitiveIndex}: Gaussian Splatting content is ignored because UnitySplats is not installed");
            return;
        }

        Primitive primitive = mesh.primitives[primitiveIndex];
        if (primitive.mode != PrimitiveMode.POINTS) {
            Debug.LogWarning($"mesh {meshIndex} primitive {primitiveIndex}: Only POINTS primitives are supported for Gaussians Splatting");
            return;
        }
        if (!primitive.HasExtensions() || !primitive.extensions.Has("KHR_gaussian_splatting"))
        {
            Debug.LogWarning($"mesh {meshIndex} primitive {primitiveIndex}: Expect a KHR_gaussian_splatting extension");
            return;
        }
        var KHR_gaussian_splatting = primitive.extensions.KHR_gaussian_splatting;
        string kernel = KHR_gaussian_splatting.kernel;
        if (kernel != "ellipse") {
            Debug.LogWarning($"mesh {meshIndex} primitive {primitiveIndex}: Unsupported Gaussian Splatting kernel {kernel}");
            return;
        }

        string scaleEncoding = "linear";
        if (primitive.HasExtras())
        {
           var extras = primitive.extras;
           if (extras.Has("scaleEncoding")) {
                scaleEncoding = extras.Get("scaleEncoding").GetString();
           }
        }

        // Static model
        DataTree gsPositions = null;
        DataTree gsRotations = null;
        DataTree gsScales = null;
        DataTree gsOpacities = null;
        DataTree[] gsShs = null;
        GaussianModel model = null;
        long gaussianCount;
        try
        {
            gsPositions = primitive.GetAttribute("POSITION").GetTensor();
            gaussianCount = gsPositions.GetTensorSize(0);
            Debug.Log($"mesh {meshIndex} primitive {primitiveIndex}: Found {gaussianCount} Gaussians");
            gsRotations = primitive.GetAttribute("KHR_gaussian_splatting:ROTATION").GetTensor();
            gsScales = primitive.GetAttribute("KHR_gaussian_splatting:SCALE").GetTensor();
            if (scaleEncoding == "log")
            {
                if (gsScales.GetScalarType() != ScalarType.Float || gsScales.GetTensorDim() != 2 ||
                    gsScales.GetTensorSize(0) != gaussianCount || gsScales.GetTensorSize(1) != 3)
                    throw new ArgumentException($"mesh {meshIndex} primitive {primitiveIndex}: Gaussian scales must be a float tensor with shape [gaussianCount, 3].");

                float[] logScales = gsScales.GetValues<float>();
                var linearScales = new float[checked((int)gaussianCount), 3];
                for (int gaussian = 0; gaussian < linearScales.GetLength(0); gaussian++)
                    for (int axis = 0; axis < 3; axis++)
                        linearScales[gaussian, axis] = Mathf.Exp(logScales[3 * gaussian + axis]);

                ReplaceTensor(ref gsScales, linearScales);
            }
            if (!meshTransform.Equals(Matrix4x4.identity))
                TransformGaussianGeometry(meshTransform, gaussianCount, ref gsPositions, ref gsRotations, ref gsScales);
            gsOpacities = primitive.GetAttribute("KHR_gaussian_splatting:OPACITY").GetTensor();
            gsShs = LoadGaussianSphericalHarmonics(primitive, gaussianCount);

            model = renderer.gameObject.AddComponent<GaussianModel>();
            model.Initialize(gsPositions, gsRotations, gsScales, gsOpacities, gsShs);
        }
        catch
        {
            if (model != null)
            {
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(model);
                else
                    UnityEngine.Object.DestroyImmediate(model);
            }
            if (!ReferenceEquals(gsPositions, null)) gsPositions.Dispose();
            if (!ReferenceEquals(gsRotations, null)) gsRotations.Dispose();
            if (!ReferenceEquals(gsScales, null)) gsScales.Dispose();
            if (!ReferenceEquals(gsOpacities, null)) gsOpacities.Dispose();
            if (gsShs != null)
                foreach (DataTree sh in gsShs) sh.Dispose();
            throw;
        }
        model.colorSpace = KHR_gaussian_splatting.colorSpace;

        // The avatar-level renderer combines every Gaussian model after meshes and skins load.
        renderer.enabled = false;

        // Stitching
        if (KHR_gaussian_splatting.HasExtensions() && KHR_gaussian_splatting.extensions.Has("MPEG_gaussian_splatting_transport"))
        {
            var MPEG_gaussian_splatting_transport = KHR_gaussian_splatting.extensions.MPEG_gaussian_splatting_transport;

            var shEncoding = MPEG_gaussian_splatting_transport.shEncoding;
            string layout = shEncoding.layout;
            long maxDegree = shEncoding.maxDegree;
            bool dcFromColor0 = shEncoding.dcFromColor0;

            var stitching = MPEG_gaussian_splatting_transport.stitching;
            SetGaussianStitching(model, stitching, meshTransform);
            
            long stitchingMeshIndex = stitching.mesh.GetPropertyIndex();
            long stitchingPrimitiveIndex = stitching.primitive;
            if (!meshProperties.ContainsKey((stitchingMeshIndex, stitchingPrimitiveIndex))) {
                SetTriangleMesh(renderer, stitching.mesh, stitchingPrimitiveIndex, meshTransform, options);
            }
            uint[] indexValues = meshProperties[(stitchingMeshIndex, stitchingPrimitiveIndex)].indices;

            var bakedMesh = renderer.gameObject.AddComponent<BakedMesh>();
            var updater = renderer.gameObject.AddComponent<GaussianStitchingUpdater>();
            updater.Initialize(model, bakedMesh, indexValues);
        }
    }

    private static void SetGaussianStitching(GaussianModel model, GaussianSplattingStitching stitching, Matrix4x4 meshTransform)
    {
        bool hasDisplacements = stitching.HasDisplacement();
        bool useDistances = !hasDisplacements && stitching.HasDistances();

        DataTree faces = null;
        DataTree weights = null;
        DataTree offsets = null;
        try
        {
            faces = stitching.faces.GetTensor();
            weights = stitching.weights.GetTensor();
            if (hasDisplacements)
                offsets = stitching.displacement.GetTensor();
            else if (useDistances)
                offsets = stitching.distances.GetTensor();
            if (!ReferenceEquals(offsets, null) && !meshTransform.Equals(Matrix4x4.identity))
            {
                DataTree original = offsets;
                offsets = TransformStitchingOffsets(original, meshTransform, model.count, useDistances);
                original.Dispose();
            }
            model.SetStitching(faces, weights, useDistances ? null : offsets, useDistances ? offsets : null);
            faces = weights = offsets = null; // The model owns the tensors now.
        }
        finally
        {
            faces?.Dispose();
            weights?.Dispose();
            offsets?.Dispose();
        }
    }

    private static DataTree TransformStitchingOffsets(DataTree offsets, Matrix4x4 meshTransform, long gaussianCount,
        bool useDistances)
    {
        if (useDistances)
        {
            GaussianModel.ValidateTensor(offsets, nameof(offsets), gaussianCount);
            float[] distances = offsets.GetValues<float>();
            // Reflection reverses the baked face normal. Reverse the signed distances as well.
            float scale = ((Vector3)meshTransform.GetColumn(0)).magnitude *
                          (meshTransform.determinant < 0f ? -1f : 1f);
            for (int i = 0; i < distances.Length; i++)
                distances[i] *= scale;
            return DataTree.CreateTensor(distances);
        }

        GaussianModel.ValidateTensor(offsets, nameof(offsets), gaussianCount, 3);
        Matrix4x4 transform = ToGltfAxes(meshTransform);
        float[] source = offsets.GetValues<float>();
        var displacements = new float[checked((int)gaussianCount), 3];
        for (int i = 0; i < displacements.GetLength(0); i++)
        {
            int xyz = 3 * i;
            Vector3 offset = transform.MultiplyVector(new Vector3(source[xyz], source[xyz + 1], source[xyz + 2]));
            displacements[i, 0] = offset.x;
            displacements[i, 1] = offset.y;
            displacements[i, 2] = offset.z;
        }
        return DataTree.CreateTensor(displacements);
    }

    private static Matrix4x4 ToGltfAxes(Matrix4x4 unityTransform)
    {
        Matrix4x4 reflectX = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));
        return reflectX * unityTransform * reflectX;
    }

    private static void TransformGaussianGeometry(Matrix4x4 meshTransform, long gaussianCount,
        ref DataTree positions, ref DataTree rotations, ref DataTree scales)
    {
        GaussianModel.ValidateTensor(positions, nameof(positions), gaussianCount, 3);
        GaussianModel.ValidateTensor(rotations, nameof(rotations), gaussianCount, 4);
        GaussianModel.ValidateTensor(scales, nameof(scales), gaussianCount, 3);

        // The node transform has already been converted to Unity axes. Keep the output tensors in glTF axes.
        Matrix4x4 transform = ToGltfAxes(meshTransform);
        Vector3 x = transform.GetColumn(0);
        Vector3 y = transform.GetColumn(1);
        Vector3 z = transform.GetColumn(2);
        float scaleSquared = x.sqrMagnitude;
        float tolerance = 1e-4f * scaleSquared;
        if (!(scaleSquared > 0f) ||
            Mathf.Abs(y.sqrMagnitude - scaleSquared) > tolerance ||
            Mathf.Abs(z.sqrMagnitude - scaleSquared) > tolerance ||
            Mathf.Abs(Vector3.Dot(x, y)) > tolerance ||
            Mathf.Abs(Vector3.Dot(x, z)) > tolerance ||
            Mathf.Abs(Vector3.Dot(y, z)) > tolerance)
            throw new NotSupportedException("Gaussian splat node transforms require orthogonal axes and uniform scale.");

        float nodeScale = Mathf.Sqrt(scaleSquared);
        bool transformAxes = !x.Equals(Vector3.right) || !y.Equals(Vector3.up) || !z.Equals(Vector3.forward);
        float[] sourcePositions = positions.GetValues<float>();
        float[] sourceRotations = rotations.GetValues<float>();
        float[] sourceScales = scales.GetValues<float>();
        int count = checked((int)gaussianCount);
        var transformedPositions = new float[count, 3];
        var transformedRotations = new float[count, 4];
        var transformedScales = new float[count, 3];
        for (int i = 0; i < count; i++)
        {
            int xyz = 3 * i;
            int xyzw = 4 * i;
            Vector3 position = transform.MultiplyPoint3x4(new Vector3(
                sourcePositions[xyz], sourcePositions[xyz + 1], sourcePositions[xyz + 2]));
            transformedPositions[i, 0] = position.x;
            transformedPositions[i, 1] = position.y;
            transformedPositions[i, 2] = position.z;

            Quaternion rotation = new Quaternion(
                sourceRotations[xyzw], sourceRotations[xyzw + 1], sourceRotations[xyzw + 2], sourceRotations[xyzw + 3]);
            if (transformAxes)
            {
                rotation = rotation.normalized;
                // Forward and up define the ellipsoid orientation. Reversing its third axis preserves its shape.
                rotation = Quaternion.LookRotation(
                    transform.MultiplyVector(rotation * Vector3.forward) / nodeScale,
                    transform.MultiplyVector(rotation * Vector3.up) / nodeScale);
            }
            transformedRotations[i, 0] = rotation.x;
            transformedRotations[i, 1] = rotation.y;
            transformedRotations[i, 2] = rotation.z;
            transformedRotations[i, 3] = rotation.w;
            for (int axis = 0; axis < 3; axis++)
                transformedScales[i, axis] = nodeScale * sourceScales[xyz + axis];
        }

        ReplaceTensor(ref positions, transformedPositions);
        ReplaceTensor(ref rotations, transformedRotations);
        ReplaceTensor(ref scales, transformedScales);
    }

    private static void ReplaceTensor(ref DataTree tensor, float[,] values)
    {
        DataTree original = tensor;
        tensor = DataTree.CreateTensor(values);
        original.Dispose();
    }

    private static DataTree[] LoadGaussianSphericalHarmonics(Primitive primitive, long gaussianCount)
    {
        const int maxDegree = 3;
        var harmonics = new List<DataTree>();
        try
        {
            for (int degree = 0; degree <= maxDegree; degree++)
            {
                string firstAttribute = $"KHR_gaussian_splatting:SH_DEGREE_{degree}_COEF_0";
                if (!primitive.HasAttribute(firstAttribute))
                    break;

                int coefficientCount = 2 * degree + 1;
                var values = new float[checked((int)gaussianCount), coefficientCount, 3];
                for (int coefficient = 0; coefficient < coefficientCount; coefficient++)
                {
                    string attribute = $"KHR_gaussian_splatting:SH_DEGREE_{degree}_COEF_{coefficient}";
                    if (!primitive.HasAttribute(attribute))
                        throw new SystemException($"Missing Gaussian Splatting coefficient {attribute}");

                    DataTree part = primitive.GetAttribute(attribute).GetTensor();
                    try
                    {
                        ValidateGaussianShCoefficient(part, gaussianCount, attribute);
                        float[] rgb = part.GetValues<float>();
                        for (int gaussian = 0; gaussian < values.GetLength(0); gaussian++)
                        {
                            int offset = 3 * gaussian;
                            values[gaussian, coefficient, 0] = rgb[offset];
                            values[gaussian, coefficient, 1] = rgb[offset + 1];
                            values[gaussian, coefficient, 2] = rgb[offset + 2];
                        }
                    }
                    finally
                    {
                        part.Dispose();
                    }
                }
                harmonics.Add(DataTree.CreateTensor(values));
            }

            if (harmonics.Count == 0)
                throw new SystemException("Gaussian Splatting degree-zero SH is missing");
            return harmonics.ToArray();
        }
        catch
        {
            foreach (DataTree tensor in harmonics)
                tensor.Dispose();
            throw;
        }
    }

    private static void ValidateGaussianShCoefficient(DataTree tensor, long gaussianCount, string attribute)
    {
        if (!tensor.IsTensor() || tensor.GetScalarType() != ScalarType.Float ||
            tensor.GetTensorDim() != 2 || tensor.GetTensorSize(0) != gaussianCount ||
            tensor.GetTensorSize(1) != 3)
            throw new SystemException($"Invalid Gaussian Splatting coefficient {attribute}: expected [{gaussianCount}, 3] float tensor");
    }

    public void SetPrimitiveSkinWeights(UnityEngine.Mesh unityMesh, Interdigital.Gltf2.Primitive primitive)
    {
        DataTree jointIndices, jointWeights;
        long jointPerVertex = 4;
        int vertexCount = unityMesh.vertexCount;
        (jointIndices, jointWeights) = primitive.GetAttributesJointsTensor(jointPerVertex, jointPerVertex);
        if (vertexCount != jointIndices.GetTensorSize(0) || jointPerVertex != jointIndices.GetTensorSize(1)) {
            throw new SystemException("Invalid joint indices");
        }
        if (vertexCount != jointWeights.GetTensorSize(0) || jointPerVertex != jointWeights.GetTensorSize(1)) {
            throw new SystemException("Invalid joint weights");
        }
        byte[] jointIndicesData = jointIndices.GetValues<byte>();
        float[] jointWeightsData = jointWeights.GetValues<float>();
        BoneWeight[] boneWeights = new BoneWeight[vertexCount];
        for (long vertexIndex = 0; vertexIndex < vertexCount; vertexIndex++) 
        {
            boneWeights[vertexIndex].boneIndex0 = jointIndicesData[vertexIndex * jointPerVertex + 0];
            boneWeights[vertexIndex].boneIndex1 = jointIndicesData[vertexIndex * jointPerVertex + 1];
            boneWeights[vertexIndex].boneIndex2 = jointIndicesData[vertexIndex * jointPerVertex + 2];
            boneWeights[vertexIndex].boneIndex3 = jointIndicesData[vertexIndex * jointPerVertex + 3];

            boneWeights[vertexIndex].weight0 = jointWeightsData[vertexIndex * jointPerVertex + 0];
            boneWeights[vertexIndex].weight1 = jointWeightsData[vertexIndex * jointPerVertex + 1];
            boneWeights[vertexIndex].weight2 = jointWeightsData[vertexIndex * jointPerVertex + 2];
            boneWeights[vertexIndex].weight3 = jointWeightsData[vertexIndex * jointPerVertex + 3];
        } 
        unityMesh.boneWeights = boneWeights;
    }

    public void SetSkinnedMeshRenderer(Transform transform, long nodeId, ArfParserOptions options, bool withSkin = true)
    {
        Node node = gltf.nodes[nodeId];
        if (!node.HasMesh()) {
            return;
        }

        Interdigital.Gltf2.Mesh mesh = node.mesh;
        GameObject meshGO = new GameObject(mesh.name ?? "mesh");
        meshGO.transform.SetParent(transform);
        SkinnedMeshRenderer renderer = meshGO.AddComponent<SkinnedMeshRenderer>();
        SetMesh(renderer, mesh, options);

        if (withSkin && node.HasSkin()) { 
            SetPrimitiveSkinWeights(renderer.sharedMesh, mesh.primitives[0]);
        }

        // Skin
        if (withSkin)
        { 
            Transform[] bones = null;
            Matrix4x4[] bindPoses = null;
            if (node.HasSkin()) 
            {
                Skin skin = node.skin;
                long[] jointIds = skin.joints.GetValues();
                bones = new Transform[jointIds.Length];
                Dictionary<long, int> jointId2Idx = new Dictionary<long, int>();
                for (int jointIndex = 0; jointIndex < jointIds.Length; jointIndex++) 
                {
                    long jointId = jointIds[jointIndex];    
                    Node jointNode = gltf.nodes[jointId];
                    Transform bone = null;
                    if (jointNode.HasName()) {
                        bone = new GameObject(jointNode.name).transform;
                    }
                    else {
                        bone = new GameObject(String.Format("Bone{0}", jointIndex)).transform;
                    }
                    bone.parent = transform;
                    if (jointNode.HasMatrix()) 
                    {
                        Matrix4x4 mat = UnityConvert.ToMatrix4x4(jointNode.matrix);
                        Vector3 position = mat.GetColumn(3);
                        Vector3 scale = new Vector3(
                            mat.GetColumn(0).magnitude,
                            mat.GetColumn(1).magnitude,
                            mat.GetColumn(2).magnitude
                        );
                        Quaternion rotation = Quaternion.LookRotation(
                            mat.GetColumn(2).normalized,
                            mat.GetColumn(1).normalized
                        );
                        bone.localPosition = position;
                        bone.localRotation = rotation;
                        bone.localScale = scale;
                    }
                    else
                    { 
                        if (jointNode.HasTranslation()) {
                            bone.localPosition = UnityConvert.ToTranslation(jointNode.translation);
                        }
                        else {
                            bone.localPosition = Vector3.zero;
                        }
                        if (jointNode.HasScale()) {
                            bone.localScale = UnityConvert.ToScale(jointNode.scale);
                        }
                        if (jointNode.HasRotation()) {
                            bone.localRotation = UnityConvert.ToRotation(jointNode.rotation);
                        }
                        else {
                            bone.localRotation = Quaternion.identity;
                        }
                    }
                    bones[jointIndex] = bone;
                    jointId2Idx.Add(jointId, jointIndex);
                }
                for (int jointIndex = 0; jointIndex < jointIds.Length; jointIndex++) 
                {
                    long jointId = jointIds[jointIndex];    
                    Node jointNode = gltf.nodes[jointId];
                    if (jointNode.HasChildren()) {
                        foreach (long childId in jointNode.children.GetValues()) {
                            int childIndex = jointId2Idx[childId];
                            bones[childIndex].SetParent(bones[jointIndex], false);
                        }
                    }
                }

                if (skin.HasInverseBindMatrices()) 
                {
                    DataTree ibm = skin.inverseBindMatrices.GetTensor();
                    float[] ibmData = ibm.GetValues<float>();
                    bindPoses = new Matrix4x4[jointIds.Length];
                    for (int jointIndex = 0; jointIndex < jointIds.Length; jointIndex++) {
                        bindPoses[jointIndex] = UnityConvert.ToMatrix4x4(ibmData, jointIndex * 16);
                        //if (jointIndex < 10) Debug.Log(bindPoses[jointIndex]);
                    }
                }

                renderer.sharedMesh.bindposes = bindPoses;
                renderer.bones = bones;
            }
        }

        //UnityConvert.saveVector3Ds("C:\\temp\\unity\\vertices-gltf.txt", renderer.sharedMesh.vertices);
        //UnityConvert.saveBoneWeights("C:\\temp\\unity\\boneWeights-gltf.txt", renderer.sharedMesh.boneWeights);
        //UnityConvert.saveMatrix4x4s("C:\\temp\\unity\\ibm-gltf.txt", renderer.sharedMesh.bindposes);
    }

}

}
}
