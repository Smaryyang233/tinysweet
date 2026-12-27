Shader "Hidden/TinySweet/PaintProbe"
{
    Properties
    {
        _BaseMap ("Color", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _NormalMap ("Normal", 2D) = "bump" {}
        _NormalScale ("Scale", Float) = 1
        metallicRoughnessTexture ("glTF B/G", 2D) = "white" {}
        occlusionTexture ("glTF R", 2D) = "white" {}
        metallicFactor ("Metallic", Float) = 1
        roughnessFactor ("Roughness", Float) = 1
    }
    SubShader { Pass {} }
}
