using UnityEngine;

namespace ChessFight.PawnRush.Editor
{
    // What a tool that photographs or films the game lets its camera draw into. URP gives the camera's own buffer the format of the texture
    // it draws into: in an 8-bit one all light over 1 is cut off before the bloom and the tone mapping see it. Sunlit marble comes out as one
    // flat grey and gold greenish, where the game goes on up to white and keeps some grain (PITFALLS 51). So the camera draws into a float one,
    // as the game's own buffer is, and the picture is an 8-bit copy of that.
    static class ToolPicture
    {
        public static RenderTexture Drawn(int width, int height, int msaa) =>
            Made(new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { antiAliasing = msaa });

        public static RenderTexture Shown(int width, int height) => Made(new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32));

        static RenderTexture Made(RenderTexture texture)
        {
            texture.Create();
            return texture;
        }

        // The copy taken and read into a texture as large as both (sRGB bytes, for a PNG or a film).
        public static void Read(RenderTexture drawn, RenderTexture shown, Texture2D picture)
        {
            var before = RenderTexture.active;
            Graphics.Blit(drawn, shown);
            RenderTexture.active = shown;
            picture.ReadPixels(new Rect(0f, 0f, shown.width, shown.height), 0, 0);
            picture.Apply(false);
            RenderTexture.active = before;
        }
    }
}
