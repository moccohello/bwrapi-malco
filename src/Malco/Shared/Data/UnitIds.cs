namespace Malco.Data
{
    internal static class UnitIds
    {
        public const int Ghost = 1;
        public const int Vulture = 2;
        public const int Goliath = 3;
        public const int SiegeTank = 5;
        public const int Scv = 7;
        public const int Wraith = 8;
        public const int ScienceVessel = 9;
        public const int Dropship = 11;
        public const int Battlecruiser = 12;
        public const int EdmundDuke = 23;
        public const int EdmundDukeSieged = 25;
        public const int SiegeTankSieged = 30;
        public const int Medic = 34;
        public const int Larva = 35;
        public const int Egg = 36;
        public const int Zergling = 37;
        public const int Hydralisk = 38;
        public const int Ultralisk = 39;
        public const int Drone = 41;
        public const int Overlord = 42;
        public const int Mutalisk = 43;
        public const int Guardian = 44;
        public const int Queen = 45;
        public const int Defiler = 46;
        public const int Scourge = 47;
        public const int InfestedTerran = 50;
        public const int MutaliskCocoon = 59;
        public const int Corsair = 60;
        public const int Devourer = 62;
        public const int DarkArchon = 63;
        public const int Probe = 64;
        public const int HighTemplar = 67;
        public const int Shuttle = 69;
        public const int Arbiter = 71;
        public const int Carrier = 72;
        public const int Interceptor = 73;
        public const int Reaver = 83;
        public const int Scarab = 85;
        public const int LurkerEgg = 97;
        public const int Lurker = 103;
        public const int CommandCenter = 106;
        public const int Refinery = 110;
        public const int Academy = 112;
        public const int Factory = 113;
        public const int Starport = 114;
        public const int ControlTower = 115;
        public const int ScienceFacility = 116;
        public const int CovertOps = 117;
        public const int PhysicsLab = 118;
        public const int MachineShop = 120;
        public const int EngineeringBay = 122;
        public const int Armory = 123;
        public const int Hatchery = 131;
        public const int Lair = 132;
        public const int Hive = 133;
        public const int HydraliskDen = 135;
        public const int DefilerMound = 136;
        public const int GreaterSpire = 137;
        public const int QueensNest = 138;
        public const int EvolutionChamber = 139;
        public const int UltraliskCavern = 140;
        public const int Spire = 141;
        public const int SpawningPool = 142;
        public const int Extractor = 149;
        public const int Assimilator = 157;
        public const int Observatory = 159;
        public const int CitadelOfAdun = 163;
        public const int CyberneticsCore = 164;
        public const int TemplarArchives = 165;
        public const int Forge = 166;
        public const int FleetBeacon = 169;
        public const int ArbiterTribunal = 170;
        public const int RoboticsSupportBay = 171;
        public const int MineralFieldA = 176;
        public const int MineralFieldB = 177;
        public const int MineralFieldC = 178;

        public static bool IsLarvaProducer(int unitId) => unitId is Hatchery or Lair or Hive;

        public static bool IsMorphContainer(int unitId) => unitId is Egg or MutaliskCocoon;
    }

    internal static class TechIds
    {
        public const int Lockdown = 1;
        public const int SpiderMines = 3;
        public const int DefensiveMatrix = 6;
        public const int Irradiate = 7;
        public const int CloakingField = 9;
        public const int PersonnelCloaking = 10;
        public const int DarkSwarm = 14;
        public const int Plague = 15;
        public const int Ensnare = 17;
        public const int Parasite = 18;
        public const int PsionicStorm = 19;
        public const int StasisField = 22;
        public const int DisruptionWeb = 25;
        public const int OpticalFlare = 30;
        public const int Maelstrom = 31;
        public const int NuclearStrike = 45;
    }
}
