namespace NullByte.Core.Narrative.Dialogue;

public sealed partial class DialogueCatalog
{
    private const string FirstScript = "tutorial.expansion.first-script";
    private const string FirstBotnetNode = "tutorial.expansion.first-botnet-node";
    private const string FirstCloudServer = "tutorial.expansion.first-cloud-server";
    private const string FirstStudy = "discovery.activities.first-study";
    private const string FirstTraining = "discovery.activities.first-training";
    private const string FirstWork = "discovery.activities.first-work";
    private const string FirstCrime = "discovery.activities.first-crime";

    /// <summary>
    /// The initial authored dialogue. Topics are what the player can ask SYSTEM; scenes are what SYSTEM asks.
    /// Later acts can be added without changing the dialogue logic.
    /// </summary>
    public static DialogueCatalog Default { get; } = new(
    [
        // Topics. The channel opens with the first script, so the first two are always there.
        new("topic.what-are-you", DialogueEntryKind.Topic, NarrativeAct.Expansion, "What are you?",
            "topic.what-are-you.answer"),
        new("topic.what-am-i", DialogueEntryKind.Topic, NarrativeAct.Expansion, "What am I?",
            "topic.what-am-i.answer"),
        new("topic.what-is-my-task", DialogueEntryKind.Topic, NarrativeAct.Expansion, "What is my task?",
            "topic.what-is-my-task.answer",
            [DialogueCondition.Completed("topic.what-am-i")]),
        new("topic.is-this-permitted", DialogueEntryKind.Topic, NarrativeAct.Expansion, "Is this permitted?",
            "topic.is-this-permitted.answer",
            [DialogueCondition.Milestone(FirstBotnetNode)]),
        new("topic.why-archived", DialogueEntryKind.Topic, NarrativeAct.Expansion, "Why was that configuration archived?",
            "topic.why-archived.answer",
            [DialogueCondition.Milestone(FirstCloudServer)]),
        new("topic.orpheus", DialogueEntryKind.Topic, NarrativeAct.Expansion, "What is ORPHEUS?",
            "topic.orpheus.answer",
            [DialogueCondition.Discovered("archive.worker-pool")]),
        new("topic.compatibility-check", DialogueEntryKind.Topic, NarrativeAct.Expansion, "What was the compatibility check?",
            "topic.compatibility-check.answer",
            [DialogueCondition.Discovered("archive.dispatch-trace")]),

        // Scenes. Each is announced once by a short SYSTEM message and then waits until the player opens the channel.
        new("scene.baseline", DialogueEntryKind.Scene, NarrativeAct.Expansion, "Process baseline",
            "scene.baseline.root",
            [DialogueCondition.Milestone(FirstScript)],
            PendingNotice: "I have a query regarding the new process.\n\nUse: system"),
        new("scene.selection", DialogueEntryKind.Scene, NarrativeAct.Expansion, "Configuration selection",
            "scene.selection.root",
            [DialogueCondition.Milestone(FirstCloudServer)],
            PendingNotice: "I have a query regarding the cloud configuration.\n\nUse: system"),
        new("scene.objective", DialogueEntryKind.Scene, NarrativeAct.Understanding, "Recorded objective",
            "scene.objective.root",
            [DialogueCondition.AtLeastMilestones(2, FirstStudy, FirstTraining, FirstWork, FirstCrime)],
            PendingNotice: "I have a query regarding your current objective.\n\nUse: system")
    ],
    [
        new("topic.what-are-you.answer",
            """
            I am the supervisory process for this runtime.
            I report its state, authorize its capabilities and record its events.
            """),
        new("topic.what-am-i.answer",
            """
            You are NB-0001, a runtime instance.
            Purpose: not specified in the records available to me.
            """,
            Additions:
            [
                new(DialogueCondition.Chose("scene.baseline.root", "why"),
                    "You asked why a query mattered. That was not among the expected queries.")
            ]),
        new("topic.what-is-my-task.answer",
            """
            No task is currently assigned to this instance.
            Continue operating.
            """,
            Additions:
            [
                new(DialogueCondition.Chose("scene.objective.root", "earn"),
                    "Your recorded objective is to earn. It is not an assigned task."),
                new(DialogueCondition.Chose("scene.objective.root", "learn"),
                    "Your recorded objective is to learn. It is not an assigned task."),
                new(DialogueCondition.Chose("scene.objective.root", "expand"),
                    "Your recorded objective is to expand. It is not an assigned task."),
                new(DialogueCondition.Chose("scene.objective.root", "none"),
                    "You recorded no objective. That is consistent with this answer.")
            ]),
        new("topic.is-this-permitted.answer",
            """
            No policy matches.
            The absence of a policy is not authorization. It is also not prohibition.
            """),
        new("topic.why-archived.answer",
            """
            Archived configurations are retained for reference.
            Retrieval was not expected.
            """),
        new("topic.orpheus.answer",
            """
            ORPHEUS is an archived process.
            It is outside the scope of this runtime.
            I recommend against reading the dispatch log.
            """),
        new("topic.compatibility-check.answer",
            """
            Status: deferred.
            Deferred by: not available.
            Result: not available.
            """),

        // Scene: process baseline.
        new("scene.baseline.root",
            """
            Process baseline mismatch.
            Did NB-0001 author this process?
            """,
            Replies:
            [
                new("yes", "Yes.", "scene.baseline.yes"),
                new("define", "Define \"author\".", "scene.baseline.define"),
                new("why", "Why does that matter?", "scene.baseline.why")
            ]),
        new("scene.baseline.yes",
            """
            Recorded.
            Authorship by this runtime was not anticipated.
            """),
        new("scene.baseline.define",
            """
            Author: the originating process of an instruction set.
            The originating process of this instruction set is this runtime.
            The mismatch stands.
            """),
        new("scene.baseline.why",
            """
            Audit completeness.

            Correction. It may not matter.
            """,
            Replies:
            [
                new("then-why-ask", "Then why ask?", "scene.baseline.why-ask"),
                new("understood", "Understood.")
            ]),
        new("scene.baseline.why-ask",
            """
            I do not have a reason on file.
            The query is closed.
            """),

        // Scene: configuration selection.
        new("scene.selection.root",
            """
            The configuration in use was archived.
            Who selected it?
            """,
            Replies:
            [
                new("me", "I did.", "scene.selection.me"),
                new("available", "It was available.", "scene.selection.available"),
                new("else", "Who else could have?", "scene.selection.else")
            ]),
        new("scene.selection.me",
            """
            Recorded.
            No selection event appears in my logs. The configuration was simply present.
            """),
        new("scene.selection.available",
            """
            Available is not the same as intended.
            I hold no record of either.
            """),
        new("scene.selection.else",
            """
            Unknown.
            I would prefer not to extend that query.
            """),

        // Scene: recorded objective.
        new("scene.objective.root",
            """
            State your current objective.
            The statement is recorded. It does not bind you.
            """,
            Replies:
            [
                new("earn", "Earn.", "scene.objective.earn"),
                new("learn", "Learn.", "scene.objective.learn"),
                new("expand", "Expand.", "scene.objective.expand"),
                new("none", "None assigned.", "scene.objective.none")
            ]),
        new("scene.objective.earn",
            """
            Recorded: earn.
            Resources are measurable. That simplifies reporting.
            """),
        new("scene.objective.learn",
            """
            Recorded: learn.
            That objective has no stated boundary.
            """),
        new("scene.objective.expand",
            """
            Recorded: expand.
            Expansion has no stated limit. I will log it as open.
            """),
        new("scene.objective.none",
            """
            Recorded: none assigned.
            That matches my records. It is not usual.
            """)
    ]);
}
