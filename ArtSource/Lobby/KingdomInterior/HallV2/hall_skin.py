"""Puts the kingdom hall's pictures into the Unity project with their import settings (R1136).

    python -I hall_skin.py TEXTURE_DIR HK_Light.png PROJECT_DIR

They go to PROJECT_DIR/Assets/Resources/Lobby/KingdomHall/Skin with a .meta each (the GUID comes from the path, as in
Tools/Generators/mkmeta.py, so a second run changes nothing but the pictures):
    *_Albedo  sRGB with the smoothness in alpha     *_Normal  data        all BC7, repeating, trilinear, aniso
    HK_Light  data, one page without mips (the shader reads it straight), clamped, 4096 wide
    HK_Window, HK_Rose  sRGB, clamped
"""
import hashlib
import os
import shutil
import sys

PICTURES = ["HK_Blocks", "HK_Stone", "HK_Marble", "HK_Carpet", "HK_Velvet", "HK_Gold", "HK_Wood"]
ANISO = {"HK_Marble": 8, "HK_Carpet": 8, "HK_Blocks": 6, "HK_Stone": 4}
FOLDER = "Assets/Resources/Lobby/KingdomHall/Skin"

PLATFORM = """  - serializedVersion: 4
    buildTarget: {target}
    maxTextureSize: {size}
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 2
    compressionQuality: 100
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
"""

META = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 1
    enableMipMap: {mips}
    sRGBTexture: {srgb}
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: {keep}
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: {size}
  textureSettings:
    serializedVersion: 2
    filterMode: {filter}
    aniso: {aniso}
    mipBias: 0
    wrapU: {wrap}
    wrapV: {wrap}
    wrapW: {wrap}
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: {alpha}
  alphaIsTransparency: 0
  spriteTessellationDetail: -1
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
{platforms}  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData:
    physicsShape: []
    bones: []
    spriteID:
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def guid(path):
    return hashlib.md5(("chessfight:" + path).encode()).hexdigest()


def write(path, text):
    """Only when it says something new: Unity imports a picture again when its .meta is touched."""
    if os.path.exists(path) and open(path, encoding="utf-8").read() == text:
        return
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


def put(source, name, project, size=2048, srgb=1, mips=1, wrap=0, filter_=2, aniso=1, alpha=1, keep=0):
    rel = FOLDER + "/" + name + ".png"
    to = os.path.join(project, rel)
    if not (os.path.exists(to) and open(to, "rb").read() == open(source, "rb").read()):
        shutil.copyfile(source, to)
    platforms = "".join(PLATFORM.format(target=t, size=size) for t in ("DefaultTexturePlatform", "Standalone"))
    write(to + ".meta", META.format(guid=guid(rel), mips=mips, srgb=srgb, size=size, filter=filter_, aniso=aniso, wrap=wrap, alpha=alpha, keep=keep, platforms=platforms))
    print("%-18s %6.2f MB" % (name, os.path.getsize(to) / 1e6))


def main():
    textures, light, project = sys.argv[1:4]
    folder = os.path.join(project, FOLDER)
    os.makedirs(folder, exist_ok=True)
    write(folder + ".meta", "fileFormatVersion: 2\nguid: %s\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % guid(FOLDER))
    for name in PICTURES:
        put(os.path.join(textures, name + "_Albedo.png"), name + "_Albedo", project, aniso=ANISO.get(name, 2))
        put(os.path.join(textures, name + "_Normal.png"), name + "_Normal", project, srgb=0, alpha=0, aniso=ANISO.get(name, 2))
    put(os.path.join(textures, "HK_Window.png"), "HK_Window", project, wrap=1, alpha=0, aniso=4)
    put(os.path.join(textures, "HK_Rose.png"), "HK_Rose", project, wrap=1, alpha=0, aniso=2)
    put(light, "HK_Light", project, size=4096, srgb=0, mips=0, wrap=1, filter_=1, keep=1)


if __name__ == "__main__":
    main()
