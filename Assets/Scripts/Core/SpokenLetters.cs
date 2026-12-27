namespace ChessFight.Network
{
    // R1193: the letters of what is said in a match, the ones said most first. SpeechBubbles measures them once behind a loading
    // screen: Unity makes a letter in the frame it is first measured or drawn, about a millisecond each on a fast PC.
    // Korean and Chinese were counted over some 1,300 and 700 letters of game talk written for it ("야 밀지 마", "谁推我"), the
    // Korean ones also over what the users dictated (the quotes in Docs/Project/REQUIREMENTS.md), the Chinese ones filled up
    // from the common characters. Any letter may be missing: it is then drawn when it is first said.
    public static class SpokenLetters
    {
        // Nine in ten letters of talk. Each list is in its language's own title face, every letter of it (DisplayGlyphs).
        const string Korean =
            "ㅋ어이다아야가해고리지하려로에나기거마그도는자게라봐와안시있수줘너으무서네말진여니데러내워미스았뭐잡저졌간신만구비들래한쪽" +
            "타같발은오었누됐때조부금우올크상히면트더소떨져파달막을등뒤일짜왜개심할프모사작세터했명돼배대잘치천보남위음체바빠빨판정렸" +
            "놔봤장죽의없물점문버재왕제인두디선맞를팀까던못켜끝번독처먼불겨잖밀열되새방끼친둘악갔끄웃망셋연직걸벽전중매른요쳐좀드느얼" +
            "생주용것릭준겠살팅결승클된난근앞튼운멋적찾떻집착엄왼편꺼튀먹혼답증왔눌럼잠꿀숨짓메꼴놀렉밌겼쳤깐솔꺄녕잼쟤쩐건폰화출동길" +
            "돌런예르레초커반식업습실줄람임질차분넣닥랑룩머행청받존짝관똑형또울목름복확킹노온숍퀸단박귀몇과놓쉬끊언케님병뜨폭깜뛰였탁" +
            "힘닫골담났힌겁옆탄농멍밟페풍삼씨깝쁘쌍억넷십췄헐굿땡랄랐밥섭셨졸좆쩔찌큐현계경좋표플코원애맵성션유테않감칭킬티후추갈든록";

        const string Chinese =
            "了我一来下不好走去死别么开这上你点太是等他可面后没人到什快住边看过啊的打谁救里在笑天玩个王第见干怎跑抓放手掉们再那往间小" +
            "哪跳着起要对有意思以牛真门队挡吗得刚还声推回事又定完蛋赢差惜始前中心冲跟行知道关谢哈按骑老鹰冠断滑火炸爬子骗马找自己二三" +
            "慢让卡觉大拜说准备时听为样嘛命拉把松输就次重新从头左右吧丢系厉害哎呀哇鬼东西国士主教城堡兵将军拿桥水冰弹爆墙绳傻瓜笨讨厌" +
            "烦气分公平叛徒报仇躲友最名先路网络成功做加油努力集饿吃饭困睡明今结束辛苦家漂亮错才吓怕奇怪无聊出发十秒剩几都站踩音话安静" +
            "闭嘴麦克风因所但然如果现应该想已经能假多少和地也年生会之学她而日于只作当文用方本同动两长民外身些与高进法此实理美月其种全" +
            "工儿者向情部正女问机给很业便位被电四相政海口使世信北并内化由却代产入山五万市眼体处总场师书比员九性通目华立张活难神数件表" +
            "原车白期叫常提感金何更反合计或司利受光亲界及";

        const string Latin = "etaoinshrlducmygfwpbvkxjqzETAOINSHRLDUCMYGFWPBVKXJQZ!?.,'0123456789-";

        // For a player whose game speaks `lang` (Loc.Lang). What the recogniser hears is in that language alone.
        public static string Of(string lang) =>
            lang == "ko" ? Korean + "!?.," : lang == "en" ? Latin : lang != null && lang.StartsWith("zh") ? Chinese : "";

        // A letter for each font a bubble may be in, as other players' words come in their own language: the three title faces
        // (Korean, the language shown, Chinese), and the last one none of them has, for the body font.
        public static readonly string[] OfEach = { "가", "A", "谁", "誰" };
    }
}
