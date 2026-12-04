using System.Text.Json.Serialization;
using Tily.Core.Session;

namespace Tily.Core.Stats;

[JsonConverter(typeof(LenientStringEnumConverter<StatKind>))]
public enum StatKind
{
    [JsonStringEnumMemberName("agentTurns")] AgentTurns,
    [JsonStringEnumMemberName("agentSessions")] AgentSessions,
    [JsonStringEnumMemberName("subagents")] Subagents,
    [JsonStringEnumMemberName("toolUses")] ToolUses,
    [JsonStringEnumMemberName("bashUses")] BashUses,
    [JsonStringEnumMemberName("readUses")] ReadUses,
    [JsonStringEnumMemberName("editUses")] EditUses,
    [JsonStringEnumMemberName("searchUses")] SearchUses,
    [JsonStringEnumMemberName("questionsAnswered")] QuestionsAnswered,
    [JsonStringEnumMemberName("contextPeak")] ContextPeak,
    [JsonStringEnumMemberName("parallelAgents")] ParallelAgents,
    [JsonStringEnumMemberName("shinyEncounters")] ShinyEncounters,
    [JsonStringEnumMemberName("pets")] Pets,
    [JsonStringEnumMemberName("throws")] Throws,
    [JsonStringEnumMemberName("fetches")] Fetches,
    [JsonStringEnumMemberName("highFives")] HighFives,
    [JsonStringEnumMemberName("stored")] Stored,
    [JsonStringEnumMemberName("goreExplosions")] GoreExplosions,
    [JsonStringEnumMemberName("minutesOpen")] MinutesOpen,
    [JsonStringEnumMemberName("nightMinutes")] NightMinutes,
    [JsonStringEnumMemberName("daysUsed")] DaysUsed,
    [JsonStringEnumMemberName("bestStreak")] BestStreak,
    [JsonStringEnumMemberName("workspacesCreated")] WorkspacesCreated,
    [JsonStringEnumMemberName("tabsCreated")] TabsCreated,
    [JsonStringEnumMemberName("panesCreated")] PanesCreated,
    [JsonStringEnumMemberName("paletteCommands")] PaletteCommands,
    [JsonStringEnumMemberName("worktreesCreated")] WorktreesCreated,
    [JsonStringEnumMemberName("commits")] Commits,
    [JsonStringEnumMemberName("pushes")] Pushes,
    [JsonStringEnumMemberName("conflictsResolved")] ConflictsResolved,
    [JsonStringEnumMemberName("mergeRequests")] MergeRequests,
    [JsonStringEnumMemberName("adventDoors")] AdventDoors,
    [JsonStringEnumMemberName("snowballs")] Snowballs,
    [JsonStringEnumMemberName("errorFreeDays")] ErrorFreeDays,
    [JsonStringEnumMemberName("subagentsInADay")] SubagentsInADay,
    [JsonStringEnumMemberName("seasonContextPeak")] SeasonContextPeak,
    [JsonStringEnumMemberName("christmasEveCommits")] ChristmasEveCommits,
    [JsonStringEnumMemberName("truces")] Truces,
    [JsonStringEnumMemberName("sleighGreetings")] SleighGreetings,
    [JsonStringEnumMemberName("hotChocolates")] HotChocolates,
    [JsonStringEnumMemberName("sleighGifts")] SleighGifts,
    [JsonStringEnumMemberName("firstSteps")] FirstSteps
}

[JsonConverter(typeof(JsonStringEnumConverter<StatGroup>))]
public enum StatGroup
{
    [JsonStringEnumMemberName("agents")] Agents,
    [JsonStringEnumMemberName("companions")] Companions,
    [JsonStringEnumMemberName("usage")] Usage,
    [JsonStringEnumMemberName("git")] Git,
    [JsonStringEnumMemberName("noel")] Noel
}

[JsonConverter(typeof(JsonStringEnumConverter<CosmeticSlot>))]
public enum CosmeticSlot
{
    [JsonStringEnumMemberName("hat")] Hat,
    [JsonStringEnumMemberName("face")] Face,
    [JsonStringEnumMemberName("skin")] Skin,
    [JsonStringEnumMemberName("trail")] Trail,
    [JsonStringEnumMemberName("animation")] Animation
}

[JsonConverter(typeof(JsonStringEnumConverter<AchievementTier>))]
public enum AchievementTier
{
    [JsonStringEnumMemberName("common")] Common,
    [JsonStringEnumMemberName("rare")] Rare,
    [JsonStringEnumMemberName("legendary")] Legendary
}
