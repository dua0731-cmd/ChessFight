using System.Collections.Generic;
using Steamworks;

namespace ChessFight.Network
{
    /// <summary>
    /// R1225: where in the world this PC is, as coarsely as a match's line needs it: the nearest of Valve's relay cities by the
    /// pings Steam has already measured for itself. Reading only - it asks Steam to measure nothing. The cities are written out
    /// here because the wrapper's list call (GetPOPList) hands room for one alone: Valve's relay list as CS2 had it on
    /// 9 November 2026, without mainland China's (this game may not use those), and Mumbai's and Chennai's older codes. One
    /// Steam does not know answers -1 and is passed over; a new one is missing until it is added.
    /// </summary>
    public static class SteamRegion
    {
        static readonly string[] Cities =
        {
            "ams", "유럽 암스테르담", "fra", "유럽 프랑크푸르트", "fsn", "유럽 팔켄슈타인", "lhr", "유럽 런던", "par", "유럽 파리",
            "mad", "유럽 마드리드", "vie", "유럽 빈", "waw", "유럽 바르샤바", "sto", "유럽 스톡홀름", "sto2", "유럽 스톡홀름", "hel", "유럽 헬싱키",
            "iad", "북미 동부 버지니아", "atl", "북미 동부 애틀랜타", "ord", "북미 중부 시카고", "dfw", "북미 중부 댈러스",
            "lax", "북미 서부 로스앤젤레스", "sea", "북미 서부 시애틀", "eat", "북미 서부 웨나치",
            "gru", "남미 상파울루", "eze", "남미 부에노스아이레스", "scl", "남미 산티아고", "lim", "남미 리마",
            "seo", "한국 서울", "tyo", "일본 도쿄", "hkg", "홍콩", "sgp", "동남아 싱가포르",
            "bom", "인도 뭄바이", "bom2", "인도 뭄바이", "maa", "인도 첸나이", "maa2", "인도 첸나이",
            "dxb", "중동 두바이", "dfjr", "중동 푸자이라", "syd", "호주 시드니", "gum", "괌", "jnb", "아프리카 요하네스버그",
        };

        /// <summary>"유럽 프랑크푸르트 (fra, 12 ms)"; "" while Steam has measured none.</summary>
        public static string Nearest()
        {
            int best = Best(out int least);
            return best < 0 ? "" : Cities[best + 1] + " (" + Cities[best] + ", " + least + " ms)";
        }
        /// <summary>R1230: the same as a code and a number ("fra", 12); false while Steam has measured none.</summary>
        public static bool Nearest(out string city, out int ping)
        {
            int best = Best(out ping);
            city = best < 0 ? "" : Cities[best];
            return best >= 0;
        }
        static int Best(out int least)
        {
            int best = -1;
            least = int.MaxValue;
            for (int i = 0; i < Cities.Length; i += 2)
            {
                int ping = SteamNetworkingUtils.GetDirectPingToPOP(new SteamNetworkingPOPID(Number(Cities[i])));
                if (ping < 0 || ping >= least) continue;
                least = ping;
                best = i;
            }
            return best;
        }

        /// <summary>R1230: this PC's round trip to every city of the list that Steam knows it to, by the best way through its relays (a
        /// connection between two players goes in near the one and out near the other).</summary>
        public static Dictionary<string, int> Pings()
        {
            var pings = new Dictionary<string, int>();
            for (int i = 0; i < Cities.Length; i += 2)
            {
                var city = new SteamNetworkingPOPID(Number(Cities[i]));
                int ping = SteamNetworkingUtils.GetPingToDataCenter(city, out SteamNetworkingPOPID _);
                if (ping < 0) ping = SteamNetworkingUtils.GetDirectPingToPOP(city);
                if (ping >= 0) pings[Cities[i]] = ping;
            }
            return pings;
        }

        // Valve's CalculateSteamNetworkingPOPIDFromString: three letters, and a fourth in the top byte.
        static uint Number(string code) =>
            (uint)code[0] << 16 | (uint)code[1] << 8 | code[2] | (code.Length > 3 ? (uint)code[3] << 24 : 0);
    }
}
