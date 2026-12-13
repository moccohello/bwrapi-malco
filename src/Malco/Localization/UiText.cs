using System;
using System.Collections.Generic;
using Malco.Configuration.Models;

namespace Malco.Localization
{
    internal static class UiText
    {
        private static readonly Dictionary<string, string> Korean = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Searching for StarCraft", "스타크래프트를 찾는 중" },
            { "Connecting to StarCraft", "스타크래프트에 연결 중" },
            { "Waiting for a match", "경기를 기다리는 중" },
            { "In match", "경기 중" },
            { "Watching a replay", "리플레이 보는 중" },
            { "Observing a match", "관전 중" },
            { "Connection failed", "연결 실패" },
            { "different privileges", "실행 권한이 다름" },
            { "unsupported game version", "지원하지 않는 게임 버전" },
            { "restart StarCraft", "스타크래프트를 다시 시작해 주세요" },
            { "Restart StarCraft", "스타크래프트를 다시 시작해 주세요" },
            { "This StarCraft holds another version of the Malco game module. Malco connects once StarCraft restarts.", "켜져 있는 스타크래프트에 다른 버전의 Malco 연결 모듈이 들어 있습니다. 스타크래프트를 다시 켜면 Malco가 연결됩니다." },
            { "could not load into the game", "게임에 연결 모듈을 넣지 못함" },
            { "no response", "응답 없음" },
            { "unexpected error", "예상하지 못한 오류" },
            { "Show HUD", "HUD 표시" },
            { "Start StarCraft with Malco", "Malco를 켤 때 스타크래프트도 실행" },
            { "When StarCraft is not running as Malco starts, Malco asks Battle.net to start it.", "Malco를 켤 때 스타크래프트가 꺼져 있으면 Battle.net으로 실행합니다." },
            { "Done", "완료" },
            { "Cancel", "취소" },
            { "Off", "꺼짐" },
            { "All off", "모두 끄기" },
            { "All on", "모두 켜기" },
            { "Worker count", "일꾼 수" },
            { "Classic green", "클래식 녹색" },
            { "White", "흰색" },
            { "Icon size", "아이콘 크기" },
            { "Small", "작게" },
            { "Medium", "보통" },
            { "Large", "크게" },
            { "Energy number", "마나 숫자" },
            { "Hidden", "미표시" },
            { "Language", "언어" },
            { "Terran", "테란" },
            { "Zerg", "저그" },
            { "Protoss", "프로토스" },
            { "Quit Malco", "Malco 종료" },
            { "On units", "유닛 위 표시" },
            { "Edit HUD layout", "HUD 배치 편집" },
            { "Restore defaults", "기본값으로 되돌리기" },
            { "Available during a match or replay.", "경기나 리플레이 중에만 편집할 수 있습니다." },
            { "Malco settings", "Malco 설정" },
            { "Open Malco settings", "Malco 설정 열기" },
            { "Close", "닫기" },
            { "Back", "뒤로" },
            { "No matches.", "일치하는 항목이 없습니다." },
            { "Preparing icons.", "아이콘을 준비하는 중입니다." },
            { "All", "전체" },
            { "Default layout", "기본 배치" },
            { "Drag a panel to move it. Turn the wheel over it to change its icon size.", "패널을 끌어 옮기고, 휠로 아이콘 크기를 바꿉니다." },
            { "Drag a corner or edge to resize. Arrows move it; Shift+Arrows resize it.", "모서리나 가장자리를 끌면 크기가 바뀝니다. 방향키는 이동, Shift+방향키는 크기입니다." },
            { "Click a panel to show its on and off buttons. Esc cancels.", "패널을 누르면 켜기·끄기 버튼이 나옵니다. Esc는 취소입니다." },
            { "Turn off", "끄기" },
            { "Turn on", "켜기" },
            { "Malco settings (available while StarCraft runs)", "Malco 설정 (스타크래프트를 켜면 열 수 있습니다)" },
            { "Malco settings (could not start)", "Malco 설정 (시작하지 못함)" },
            { "Install update ({0})", "업데이트 설치 ({0})" },
            { "A required update is available. It installs after the match", "필수 업데이트가 있습니다. 경기가 끝나면 설치합니다" },
            { "An update is available. Install it from the tray menu.", "업데이트할 수 있습니다. 트레이 메뉴에서 설치하세요." },
            { "Malco required update", "Malco 필수 업데이트" },
            { "It installs after the match.", "경기가 끝나면 설치합니다." },
            { "Installation starts shortly.", "곧 설치를 시작합니다." },
            { "Malco settings cannot open on this screen. Open them from the main menu or in a match.", "이 화면에서는 Malco 설정을 열 수 없습니다. 메인 로비나 경기 중에 열어 주세요." },
            { "Malco is on. Settings: Ctrl+Shift+F8", "Malco가 켜졌습니다. 설정: Ctrl+Shift+F8" },
            { "Displays", "표시 항목" },
            { "Screen panels", "화면 정보판" },
            { "On the battlefield", "전장 위" },
            { "Number color", "숫자 색" },
            { "Army count", "유닛 수" },
            { "Icons of your combat units with how many you have.", "가진 전투 유닛을 아이콘과 개수로 보여 줍니다." },
            { "Units to show", "보여 줄 유닛" },
            { "Building count", "건물 수" },
            { "Icons of your buildings with how many you have.", "가진 건물을 아이콘과 개수로 보여 줍니다." },
            { "Buildings to show", "보여 줄 건물" },
            { "Finished upgrades", "끝난 업그레이드" },
            { "Upgrade levels and research you already have.", "이미 끝낸 업그레이드 단계와 연구를 보여 줍니다." },
            { "Upgrades to show", "보여 줄 업그레이드" },
            { "Ready to research", "지금 연구할 수 있는 것" },
            { "Upgrades and research you can start right now. Ones you cannot start yet are dimmed.", "지금 시작할 수 있는 업그레이드·연구를 보여 줍니다. 아직 시작할 수 없는 것은 흐리게 보입니다." },
            { "Upgrades and research you can start now.", "지금 시작할 수 있는 업그레이드·연구를 보여 줍니다." },
            { "Research to list", "보여 줄 연구" },
            { "Research finishing soon", "곧 끝나는 연구" },
            { "Time left on upgrades and research in progress.", "진행 중인 업그레이드·연구의 남은 시간입니다." },
            { "The whole time", "진행하는 내내" },
            { "Start showing", "보이기 시작" },
            { "{0} seconds before", "{0}초 전" },
            { "Research to show", "보여 줄 연구" },
            { "Where units are going", "유닛 이동 경로" },
            { "Lines to where selected units and defenses are headed.", "선택한 유닛·방어 건물이 향하는 곳에 선을 긋습니다." },
            { "Rally lines", "랠리 지점 선" },
            { "A line from the selected production building to its rally point.", "선택한 생산 건물에서 랠리 지점까지 선을 긋습니다." },
            { "Workers on minerals", "미네랄 일꾼 수" },
            { "How many workers mine at each base, shown by its minerals.", "미네랄을 캐는 일꾼 수를 기지마다 보여 줍니다." },
            { "Workers on gas", "가스 일꾼 수" },
            { "How many workers harvest each gas building.", "가스 건물마다 일하는 일꾼 수를 보여 줍니다." },
            { "Unexplored terrain", "미탐험 지형" },
            { "Shows the ground and resources of places you have not explored yet instead of hiding them in black.", "아직 가 보지 않은 곳의 지형과 자원을 검게 가리지 않고 보여 줍니다." },
            { "Shows the ground, resources and neutral buildings of places you have not explored yet on the screen and the minimap, dimmer than places you have explored. Players' units and buildings there stay hidden.", "아직 가 보지 않은 곳의 지형과 자원, 중립 건물을 화면과 미니맵에 보여 줍니다. 가 본 곳보다는 흐리게 보입니다. 그곳에 있는 플레이어의 유닛과 건물은 보이지 않습니다." },
            { "Number size", "숫자 크기" },
            { "Passengers in transports", "수송 유닛에 탄 유닛" },
            { "Icons and counts of the units loaded in each transport.", "수송 유닛에 탄 유닛을 아이콘과 개수로 보여 줍니다." },
            { "Next larva timer", "다음 라바까지 남은 시간" },
            { "Time until the next larva appears.", "다음 라바가 생길 때까지 남은 시간입니다." },
            { "What eggs become", "알·고치가 될 유닛" },
            { "An icon above eggs and cocoons showing the unit they turn into.", "알·고치가 무엇으로 변하는지 아이콘으로 보여 줍니다." },
            { "Spell time left", "마법 남은 시간" },
            { "Time left on lasting spells such as Lockdown, Stasis Field, Dark Swarm, and Psionic Storm.", "락다운·스테이시스 필드·다크 스웜·사이오닉 스톰처럼 한동안 남는 마법이 얼마나 남았는지 보여 줍니다." },
            { "Time left on lasting spells, over units and in the selection panel.", "지속 마법이 얼마나 남았는지 유닛 위와 선택 칸에 보여 줍니다." },
            { "Burrowed units", "버로우한 유닛" },
            { "An icon where Zerg units are burrowed. Enemy ones only while detected; stacked units show a count.", "땅속에 숨은 저그 유닛 자리에 아이콘을 보여 줍니다. 상대 유닛은 디텍트된 동안만 보이고, 겹친 유닛은 개수로 보입니다." },
            { "An icon where Zerg units are burrowed.", "땅속에 숨은 저그 유닛 자리에 아이콘을 보여 줍니다." },
            { "Spell readiness", "기술 준비 표시" },
            { "Find a display, unit, or upgrade", "기능·유닛·업그레이드 찾기" },
            { "General", "일반" },
            { "Turning this off hides every display until Malco starts again.", "끄면 Malco를 다시 켤 때까지 모든 표시를 숨깁니다." },
            { "Off, so these do not show.", "꺼져 있어 화면에 나오지 않습니다." },
            { "Restore all Malco settings?", "Malco 설정을 모두 되돌릴까요?" },
            { "All Malco settings go back to how they were at first.", "Malco 설정을 모두 처음 상태로 되돌립니다." },
            { "Restore Malco settings", "Malco 설정 되돌리기" },
            { "Malco language", "Malco 언어" },
            { "Malco is not responding. Trying again.", "Malco가 응답하지 않습니다. 다시 시도하는 중입니다." },
            { "Idle and total worker counts. The idle count lights up while any worker is idle.", "쉬는 일꾼과 전체 일꾼 수를 보여 줍니다. 쉬는 일꾼이 있으면 그 숫자가 밝게 빛납니다." },
            { "Idle and total worker counts.", "쉬는 일꾼과 전체 일꾼 수를 보여 줍니다." },
            { "Where to show", "보여 주는 곳" },
            { "Above units", "유닛 위" },
            { "Selection panel", "선택 칸" },
            { "Both", "둘 다" },
            { "What to show for each unit", "유닛마다 보여 줄 것" },
            { "A caster's energy as a number, and a dot for each chosen ability when it is ready. Pick any mix per unit. With several units selected, the bottom selection panel shows energy like 231/250.", "유닛마다 마나 숫자와, 고른 기술을 쓸 수 있을 때 켜지는 점을 보여 줍니다. 여러 개를 함께 고를 수 있습니다. 여러 유닛을 고르면 아래 선택 칸에 231/250처럼 보입니다." },
            { "A caster's energy or whether its spell is ready.", "마법 유닛의 마나나 기술 준비 상태를 보여 줍니다." },
            { "Spells to show", "보여 줄 마법" },
            { "Units under attack", "공격받는 유닛 강조" },
            { "Your units that a visible enemy is going after slowly turn red.", "보이는 적이 노리는 내 유닛이 서서히 붉어집니다." },
            { "Your units that a visible enemy is going after slowly turn red. The selection panel shows it only when two or more units are selected.", "보이는 적이 노리는 내 유닛이 서서히 붉어집니다. 선택 칸에는 유닛을 둘 이상 골랐을 때만 보입니다." }
        };

        private static readonly Dictionary<string, string> KoreanGameTerms = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Marine", "마린" }, { "Ghost", "고스트" }, { "Vulture", "벌쳐" }, { "Goliath", "골리앗" }, { "Siege Tank", "시즈 탱크" },
            { "SCV", "SCV" }, { "Wraith", "레이스" }, { "Science Vessel", "사이언스 베슬" }, { "Dropship", "드롭십" },
            { "Battlecruiser", "배틀크루저" }, { "Spider Mine", "벌쳐 스파이더 마인" }, { "Firebat", "파이어뱃" }, { "Medic", "메딕" },
            { "Larva", "라바" }, { "Zergling", "저글링" }, { "Hydralisk", "히드라리스크" }, { "Ultralisk", "울트라리스크" },
            { "Broodling", "브루들링" }, { "Drone", "드론" }, { "Overlord", "오버로드" }, { "Mutalisk", "뮤탈리스크" },
            { "Guardian", "가디언" }, { "Queen", "퀸" }, { "Defiler", "디파일러" }, { "Scourge", "스컬지" },
            { "Infested Terran", "인페스티드 테란" }, { "Valkyrie", "발키리" }, { "Corsair", "커세어" }, { "Dark Templar", "다크 템플러" },
            { "Devourer", "디바우러" }, { "Dark Archon", "다크 아콘" }, { "Probe", "프로브" }, { "Zealot", "질럿" },
            { "Dragoon", "드라군" }, { "High Templar", "하이 템플러" }, { "Archon", "아콘" }, { "Shuttle", "셔틀" },
            { "Scout", "스카우트" }, { "Arbiter", "아비터" }, { "Carrier", "캐리어" }, { "Reaver", "리버" }, { "Observer", "옵저버" },
            { "Lurker", "러커" }, { "Command Center", "커맨드 센터" }, { "Comsat Station", "콤샛 스테이션" },
            { "Nuclear Silo", "뉴클리어 사일로" }, { "Supply Depot", "서플라이 디포" }, { "Refinery", "리파이너리" },
            { "Barracks", "배럭스" }, { "Academy", "아카데미" }, { "Factory", "팩토리" }, { "Starport", "스타포트" },
            { "Control Tower", "컨트롤 타워" }, { "Science Facility", "사이언스 퍼실리티" }, { "Covert Ops", "코버트 옵스" },
            { "Physics Lab", "피직스 랩" }, { "Machine Shop", "머신 샵" }, { "Engineering Bay", "엔지니어링 베이" },
            { "Armory", "아머리" }, { "Missile Turret", "미사일 터렛" }, { "Bunker", "벙커" },
            { "Infested Command Center", "인페스티드 커맨드 센터" }, { "Hatchery", "해처리" }, { "Lair", "레어" }, { "Hive", "하이브" },
            { "Nydus Canal", "나이더스 커널" }, { "Hydralisk Den", "히드라리스크 덴" }, { "Defiler Mound", "디파일러 마운드" },
            { "Greater Spire", "그레이터 스파이어" }, { "Queen's Nest", "퀸스 네스트" }, { "Evolution Chamber", "에볼루션 체임버" },
            { "Ultralisk Cavern", "울트라리스크 캐번" }, { "Spire", "스파이어" }, { "Spawning Pool", "스포닝 풀" },
            { "Creep Colony", "크립 콜로니" }, { "Spore Colony", "스포어 콜로니" }, { "Sunken Colony", "성큰 콜로니" },
            { "Extractor", "익스트렉터" }, { "Nexus", "넥서스" }, { "Robotics Facility", "로보틱스 퍼실리티" }, { "Pylon", "파일론" },
            { "Assimilator", "어시밀레이터" }, { "Observatory", "옵저버토리" }, { "Gateway", "게이트웨이" },
            { "Photon Cannon", "포톤 캐논" }, { "Citadel of Adun", "시타델 오브 아둔" }, { "Cybernetics Core", "사이버네틱스 코어" },
            { "Templar Archives", "템플러 아카이브스" }, { "Forge", "포지" }, { "Stargate", "스타게이트" }, { "Fleet Beacon", "플릿 비콘" },
            { "Arbiter Tribunal", "아비터 트라이뷰널" }, { "Robotics Support Bay", "로보틱스 서포트 베이" },
            { "Shield Battery", "쉴드 배터리" },
            { "Terran Infantry Armor", "보병 방어력" }, { "Terran Vehicle Plating", "차량 방어력" },
            { "Terran Ship Plating", "우주선 방어력" }, { "Zerg Carapace", "갑피" }, { "Zerg Flyer Carapace", "비행체 갑피" },
            { "Protoss Ground Armor", "지상 방어력" }, { "Protoss Air Armor", "공중 방어력" },
            { "Terran Infantry Weapons", "보병 공격력" }, { "Terran Vehicle Weapons", "차량 공격력" },
            { "Terran Ship Weapons", "우주선 공격력" }, { "Zerg Melee Attacks", "근접 공격력" },
            { "Zerg Missile Attacks", "미사일 어택" }, { "Zerg Flyer Attacks", "비행체 공격" },
            { "Protoss Ground Weapons", "지상 공격력" }, { "Protoss Air Weapons", "공중 공격력" },
            { "Protoss Plasma Shields", "플라스마 쉴드" }, { "U 238 Shells", "U-238 쉘" }, { "Ion Thrusters", "이온 스러스터" },
            { "Titan Reactor", "타이탄 리액터" }, { "Ocular Implants", "오큘러 임플란츠" }, { "Moebius Reactor", "뫼비우스 리액터" },
            { "Apollo Reactor", "아폴로 리액터" }, { "Colossus Reactor", "콜로서스 리액터" }, { "Ventral Sacs", "벤트럴 섹" },
            { "Antennae", "안테나" }, { "Pneumatized Carapace", "뉴머타이즈드 캐러페이스" }, { "Metabolic Boost", "메타볼릭 부스트" },
            { "Adrenal Glands", "아드레날린 글랜즈" }, { "Muscular Augments", "머스큘러 아규먼츠" }, { "Grooved Spines", "그루브드 스파인스" },
            { "Gamete Meiosis", "게미트 마이오시스" }, { "Metasynaptic Node", "메타시냅틱 노드" }, { "Singularity Charge", "싱귤라리티 차지" },
            { "Leg Enhancements", "레그 인핸스먼트" }, { "Scarab Damage", "스캐럽 공격력" }, { "Reaver Capacity", "리버 수용력" },
            { "Gravitic Drive", "그래비틱 드라이브" }, { "Sensor Array", "센서 어레이" }, { "Gravitic Boosters", "그래비틱 부스터" },
            { "Khaydarin Amulet", "케이다린 아뮬렛" }, { "Apial Sensors", "에이피얼 센서" }, { "Gravitic Thrusters", "그래비틱 스러스터" },
            { "Carrier Capacity", "캐리어 수용력" }, { "Khaydarin Core", "케이다린 코어" }, { "Argus Jewel", "아르거스 쥬얼" },
            { "Argus Talisman", "아르거스 탈리스먼" }, { "Caduceus Reactor", "카두세우스 리액터" },
            { "Chitinous Plating", "카이트너스 플레이팅" }, { "Anabolic Synthesis", "아나볼릭 신테시스" },
            { "Charon Boosters", "카론 부스터" }, { "Stim Packs", "스팀 팩" }, { "Lockdown", "락다운" },
            { "EMP Shockwave", "EMP 쇼크웨이브" }, { "Spider Mines", "스파이더 마인" }, { "Scanner Sweep", "스캐너 스윕" },
            { "Tank Siege Mode", "공성 모드" }, { "Defensive Matrix", "디펜시브 매트릭스" }, { "Irradiate", "이래디에이트" },
            { "Yamato Gun", "야마토 건" }, { "Cloaking Field", "클로킹 필드" }, { "Personnel Cloaking", "퍼스널 클로킹" },
            { "Burrowing", "버로우" }, { "Spawn Broodlings", "브루들링 소환" }, { "Dark Swarm", "다크 스웜" }, { "Plague", "플레이그" },
            { "Consume", "컨숨" }, { "Ensnare", "인스네어" }, { "Parasite", "패러사이트" }, { "Psionic Storm", "사이오닉 스톰" },
            { "Hallucination", "할루시네이션" }, { "Recall", "리콜" }, { "Stasis Field", "스테이시스 필드" },
            { "Restoration", "리스토레이션" }, { "Disruption Web", "디스럽션 웹" }, { "Mind Control", "마인드 컨트롤" },
            { "Feedback", "피드백" }, { "Optical Flare", "옵티컬 플레어" }, { "Maelstrom", "메일스트롬" }, { "Lurker Aspect", "러커" },
            { "Nuclear Strike", "뉴클리어 스트라이크" }
        };

        private static readonly Dictionary<string, string> EnglishGameTerms = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Spider Mine", "Vulture Spider Mine" }, { "Protoss Ground Armor", "Protoss Armor" },
            { "Protoss Air Armor", "Protoss Plating" }, { "U 238 Shells", "U-238 Shells" },
            { "Charon Boosters", "Charon Booster" }, { "Spawn Broodlings", "Spawn Broodling" }
        };

        public static string CurrentLanguage { get; private set; } = MalcoPreferenceValues.English;

        public static void Initialize(string language)
        {
            CurrentLanguage = MalcoPreferenceValues.NormalizeLanguage(language);
        }

        public static string Get(string english)
        {
            if (!string.Equals(CurrentLanguage, MalcoPreferenceValues.Korean, StringComparison.Ordinal))
            {
                return english ?? string.Empty;
            }

            string translated;
            return english != null && Korean.TryGetValue(english, out translated) ? translated : english ?? string.Empty;
        }

        public static string GameName(string english)
        {
            var normalized = (english ?? string.Empty).Replace('_', ' ');
            var terms = string.Equals(CurrentLanguage, MalcoPreferenceValues.Korean, StringComparison.Ordinal)
                ? KoreanGameTerms
                : EnglishGameTerms;
            string translated;
            return terms.TryGetValue(normalized, out translated) ? translated : normalized;
        }
    }
}
