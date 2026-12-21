using UnityEngine;

namespace ChessFight.PawnRush
{
    // R1131: where the course eagles' model comes from at run time - the practice yard's eagle, TU_Eagle.fbx (the user 12-21:
    // "연습장에 있는 그 독수리 모델을 그대로 사용해줘"). The model lives in Assets/Art/Tutorial/Models (its import settings and
    // material remap are RagdollLabBuilder.TutorialDress's), outside any Resources folder, so this asset in
    // Assets/Resources/PawnRushEagle points at it and a build takes the model in with it.
    public sealed class CourseEagleLook : ScriptableObject
    {
        public const string ResourcePath = "PawnRushEagle/CourseEagleLook";

        [Tooltip("TU_Eagle.fbx (the practice yard's and the tutorial opening's eagle).")]
        public GameObject model;

        static CourseEagleLook loaded;

        public static GameObject Model
        {
            get
            {
                if (loaded == null) loaded = Resources.Load<CourseEagleLook>(ResourcePath);
                return loaded != null ? loaded.model : null;
            }
        }
    }
}
