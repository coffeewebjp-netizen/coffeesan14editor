namespace San14OfficerTool.Services;

internal static class San14Constants
{
    public const int AppId = 872410;
    public const int RecordCount = 150;
    public const int RecordSize = 1159;
    public const int OfficerIdBase = 3001;
    public const int CustomFaceBase = 0x1B58;

    public const int IdOffset = 0x0000;
    public const int FlagOffset = 0x0002;
    public const int FamilyNameOffset = 0x0004;
    public const int GivenNameOffset = 0x000A;
    public const int ExtraNameOffset = 0x0010;
    public const int Reading1Offset = 0x0016;
    public const int Reading2Offset = 0x0024;
    public const int Reading3Offset = 0x0032;
    public const int FaceIdOffset = 0x0040;
    public const int GenderOffset = 0x0042;
    public const int BirthYearOffset = 0x0043;
    public const int DeathYearOffset = 0x0045;
    public const int ShadowIdOffset = 0x0047;
    public const int FatherIdOffset = 0x0049;
    public const int MotherIdOffset = 0x004B;
    public const int SpouseIdOffset = 0x004D;
    public const int SwornSiblingIdOffset = 0x004F;
    public const int RelationId1Offset = 0x0051;
    public const int LeadershipOffset = 0x0074;
    public const int WarOffset = 0x0075;
    public const int IntelligenceOffset = 0x0076;
    public const int PoliticsOffset = 0x0077;
    public const int CharmOffset = 0x0078;
    public const int Trait1Offset = 0x0079;
    public const int Trait2Offset = 0x007B;
    public const int Trait3Offset = 0x007D;
    public const int Trait4Offset = 0x007F;
    public const int Trait5Offset = 0x0081;
    public const int FormationMaskOffset = 0x008B;
    public const int Tactic1Offset = 0x008F;
    public const int DoctrineOffset = 0x0099;
    public const int PolicyOffset = 0x009A;
    public const int PolicyLevelOffset = 0x009B;
    public const int VoiceToneOffset = 0x009C;
    public const int BiographyOffset = 0x009D;

    public const int NameChars = 3;
    public const int ReadingChars = 7;
    public const int BiographyChars = 120;
    public const int NameTextChars = NameChars;
    public const int ReadingTextChars = ReadingChars - 1;
    public const int BiographyTextChars = BiographyChars - 1;

    public static int ExpectedOfficerId(int recordIndex) => OfficerIdBase + recordIndex;
}