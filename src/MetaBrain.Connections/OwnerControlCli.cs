using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using MetaBrain.Application;
using MetaBrain.Core.Domain;
using MetaBrain.Core.Security;

namespace MetaBrain.Connections;

internal static class OwnerControlCli
{
    private static readonly JsonSerializerOptions InputJsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>
    /// The largest original file one workspace act carries in the current
    /// release line. The service enforces the same bound; checking it before
    /// the request keeps a too-large file a clear refusal instead of a cut-off
    /// owner request.
    /// </summary>
    private const int WorkspaceMaximumContentBytes = 1024 * 1024;

    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length == 0)
        {
            return Usage();
        }

        // S9-T3 contextual help: `owner --help` lists the workflow groups and
        // `owner <verb> --help` shows the exact inputs of one command. Help is
        // local text only: it starts nothing, unlocks nothing and mints no
        // authority.
        if ((args.Length == 1 && IsHelp(args[0])) || (args.Length >= 2 && IsHelp(args[1])))
        {
            var verb = args.Length >= 2 && !IsHelp(args[0]) ? args[0] : null;
            return CommandHelp(verb);
        }

        try
        {
            // `skills` is a local product group: it reaches no vault, pipe or
            // service and mints no authority. Network egress happens only here,
            // explicitly requested, to fetch one public skill file.
            if (string.Equals(args[0], "skills", StringComparison.Ordinal))
            {
                return await SkillsAsync(args[1..]).ConfigureAwait(false);
            }

            var options = CommandOptions.Parse(args[1..]);
            return args[0] switch
            {
                "help" => CommandHelp(options.Optional("--command")),
                "taxonomy" => Taxonomy(options),
                "library" => await LibrarySearchAsync(options).ConfigureAwait(false),
                "proposal-publish" => await ProposalPublishAsync(options).ConfigureAwait(false),
                "proposal-reject" => await ProposalRejectAsync(options).ConfigureAwait(false),
                "intentions" => await IntentionListAsync(options).ConfigureAwait(false),
                "intention-trigger-set" => await IntentionTriggerSetAsync(options, clear: false).ConfigureAwait(false),
                "intention-trigger-clear" => await IntentionTriggerSetAsync(options, clear: true).ConfigureAwait(false),
                "intention-context-set" => await IntentionContextSetAsync(options, disable: false).ConfigureAwait(false),
                "intention-context-disable" => await IntentionContextSetAsync(options, disable: true).ConfigureAwait(false),
                "intention-schedule-run" => await IntentionScheduleRunAsync(options).ConfigureAwait(false),
                "status" => await StatusAsync(options).ConfigureAwait(false),
                "read" => await ReadAsync(options).ConfigureAwait(false),
                "agent-read" => await AgentReadAsync(options).ConfigureAwait(false),
                "agent-context-pack" => await AgentContextPackAsync(options).ConfigureAwait(false),
                "agent-workspace-recall" => await AgentWorkspaceRecallAsync(options).ConfigureAwait(false),
                "workspace-folder-request" => await WorkspaceFolderRequestAsync(options).ConfigureAwait(false),
                "workspace-request-status" => await WorkspaceRequestStatusAsync(options).ConfigureAwait(false),
                "agent-memory-read" => await AgentMemoryReadAsync(options).ConfigureAwait(false),
                "agent-source-read" => await AgentSourceReadAsync(options).ConfigureAwait(false),
                "agent-source-snapshot-read" => await AgentSourceSnapshotReadAsync(options).ConfigureAwait(false),
                "agent-brief" => await AgentBriefAsync(options).ConfigureAwait(false),
                "agent-feedback" => await AgentFeedbackAsync(options).ConfigureAwait(false),
                "agent-feedback-read" => await AgentFeedbackReadAsync(options).ConfigureAwait(false),
                "agent-propose" => await AgentProposeAsync(options).ConfigureAwait(false),
                "agent-relation-resolve" => await AgentRelationResolveAsync(options).ConfigureAwait(false),
                "agent-relation-list" => await AgentRelationListAsync(options).ConfigureAwait(false),
                "agent-relation-create" => await AgentRelationCreateAsync(options, supersede: false).ConfigureAwait(false),
                "agent-relation-supersede" => await AgentRelationCreateAsync(options, supersede: true).ConfigureAwait(false),
                "agent-relation-unlink" => await AgentRelationTransitionAsync(options, restore: false).ConfigureAwait(false),
                "agent-relation-restore" => await AgentRelationTransitionAsync(options, restore: true).ConfigureAwait(false),
                "write" => await WriteAsync(options).ConfigureAwait(false),
                "memory-create" => await MemoryCreateAsync(options).ConfigureAwait(false),
                "memory-revise" => await MemoryReviseAsync(options).ConfigureAwait(false),
                "memory-import" => await MemoryImportAsync(options).ConfigureAwait(false),
                "memory-read" => await MemoryReadAsync(options).ConfigureAwait(false),
                "feedback-create" => await FeedbackCreateAsync(options).ConfigureAwait(false),
                "feedback-read" => await FeedbackReadAsync(options).ConfigureAwait(false),
                "proposal-read" => await ProposalReadAsync(options).ConfigureAwait(false),
                "proposal-list" => await ProposalListAsync(options).ConfigureAwait(false),
                "declassify-preview" => await DeclassifyPreviewAsync(options).ConfigureAwait(false),
                "declassify-publish" => await DeclassifyPublishAsync(options, fromProposal: false).ConfigureAwait(false),
                "declassify-proposal-publish" => await DeclassifyPublishAsync(options, fromProposal: true).ConfigureAwait(false),
                "source-create" => await SourceCreateAsync(options).ConfigureAwait(false),
                "source-revise" => await SourceReviseAsync(options).ConfigureAwait(false),
                "source-read" => await SourceReadAsync(options).ConfigureAwait(false),
                "source-enroll" => await SourceEnrollAsync(options).ConfigureAwait(false),
                "source-folder-enroll" => await SourceFolderEnrollAsync(options).ConfigureAwait(false),
                "source-folder-refresh-optin" => await SourceFolderRefreshOptInAsync(options, optIn: true).ConfigureAwait(false),
                "source-folder-refresh-optout" => await SourceFolderRefreshOptInAsync(options, optIn: false).ConfigureAwait(false),
                "source-revoke" => await SourceRevokeAsync(options).ConfigureAwait(false),
                "source-status" => await SourceStatusAsync(options).ConfigureAwait(false),
                "source-ingest" => await SourceIngestAsync(options).ConfigureAwait(false),
                "source-relocate" => await SourceRelocateAsync(options).ConfigureAwait(false),
                "source-pause" => await SourcePauseAsync(options).ConfigureAwait(false),
                "source-resume" => await SourceResumeAsync(options).ConfigureAwait(false),
                "source-refresh-optin" => await SourceRefreshOptInAsync(options, optIn: true).ConfigureAwait(false),
                "source-raw-preservation-optin" => await SourceRawPreservationOptInAsync(options, optIn: true).ConfigureAwait(false),
                "source-raw-preservation-optout" => await SourceRawPreservationOptInAsync(options, optIn: false).ConfigureAwait(false),
                "source-preserved-record-read" => await SourcePreservedRecordReadAsync(options).ConfigureAwait(false),
                "source-refresh-optout" => await SourceRefreshOptInAsync(options, optIn: false).ConfigureAwait(false),
                "source-list" => await SourceListAsync(options).ConfigureAwait(false),
                "source-refresh" => await SourceRefreshAsync(options).ConfigureAwait(false),
                "source-mapping-submit" => await SourceMappingSubmitAsync(options).ConfigureAwait(false),
                "source-mapping-resolve" => await SourceMappingResolveAsync(options).ConfigureAwait(false),
                "source-snapshot-list" => await SourceSnapshotListAsync(options).ConfigureAwait(false),
                "source-snapshot-preserve" => await SourceSnapshotPreserveAsync(options).ConfigureAwait(false),
                "source-snapshot-read" => await SourceSnapshotReadAsync(options).ConfigureAwait(false),
                "source-snapshot-retain" => await SourceSnapshotRetainAsync(options).ConfigureAwait(false),
                "source-snapshot-purge" => await SourceSnapshotPurgeAsync(options).ConfigureAwait(false),
                "research-capture" => await ResearchCaptureAsync(options).ConfigureAwait(false),
                "research-read" => await ResearchReadAsync(options).ConfigureAwait(false),
                "relation-create" => await RelationCreateAsync(options).ConfigureAwait(false),
                "relation-accept" => await RelationAcceptAsync(options).ConfigureAwait(false),
                "relation-reject" => await RelationRejectAsync(options).ConfigureAwait(false),
                "relation-unlink" => await RelationUnlinkAsync(options).ConfigureAwait(false),
                "relation-relink" => await RelationRelinkAsync(options).ConfigureAwait(false),
                "relation-read" => await RelationReadAsync(options).ConfigureAwait(false),
                "relation-list" => await RelationListAsync(options).ConfigureAwait(false),
                "cognitive-annotation-create" => await CognitiveAnnotationCreateAsync(options).ConfigureAwait(false),
                "cognitive-annotation-list" => await CognitiveAnnotationListAsync(options).ConfigureAwait(false),
                "cognitive-annotation-read" => await CognitiveAnnotationReadAsync(options).ConfigureAwait(false),
                "cognitive-annotation-query" => await CognitiveAnnotationQueryAsync(options).ConfigureAwait(false),
                "cognitive-annotation-correct" => await CognitiveAnnotationCorrectAsync(options).ConfigureAwait(false),
                "cognitive-annotation-accept" => await CognitiveAnnotationReviewAsync(options, accept: true).ConfigureAwait(false),
                "cognitive-annotation-reject" => await CognitiveAnnotationReviewAsync(options, accept: false).ConfigureAwait(false),
                "lifecycle-create" => await LifecycleCreateAsync(options).ConfigureAwait(false),
                "lifecycle-read" => await LifecycleReadAsync(options).ConfigureAwait(false),
                "lifecycle-retained-read" => await LifecycleRetainedReadAsync(options).ConfigureAwait(false),
                "lifecycle-publish" => await LifecycleTransitionAsync(options, ServiceRequestHandler.LifecyclePublishOperation).ConfigureAwait(false),
                "lifecycle-reject" => await LifecycleTransitionAsync(options, ServiceRequestHandler.LifecycleRejectProposalOperation).ConfigureAwait(false),
                "lifecycle-withdraw" => await LifecycleTransitionAsync(options, ServiceRequestHandler.LifecycleWithdrawOperation).ConfigureAwait(false),
                "lifecycle-repropose" => await LifecycleTransitionAsync(options, ServiceRequestHandler.LifecycleReProposeOperation).ConfigureAwait(false),
                "lifecycle-question-resolve" => await LifecycleTransitionAsync(options, ServiceRequestHandler.LifecycleResolveQuestionOperation).ConfigureAwait(false),
                "lifecycle-question-reopen" => await LifecycleTransitionAsync(options, ServiceRequestHandler.LifecycleReopenQuestionOperation).ConfigureAwait(false),
                "lifecycle-intention-complete" => await LifecycleTransitionAsync(options, ServiceRequestHandler.LifecycleCompleteIntentionOperation).ConfigureAwait(false),
                "lifecycle-intention-cancel" => await LifecycleTransitionAsync(options, ServiceRequestHandler.LifecycleCancelIntentionOperation).ConfigureAwait(false),
                "lifecycle-intention-supersede" => await LifecycleTransitionAsync(options, ServiceRequestHandler.LifecycleSupersedeIntentionOperation).ConfigureAwait(false),
                "lifecycle-intention-notify" => await LifecycleTransitionAsync(options, ServiceRequestHandler.LifecycleNotifyOperation).ConfigureAwait(false),
                "lifecycle-intention-acknowledge" => await LifecycleTransitionAsync(options, ServiceRequestHandler.LifecycleAcknowledgeOperation).ConfigureAwait(false),
                "lifecycle-validity-set" => await LifecycleTransitionAsync(options, ServiceRequestHandler.LifecycleSetValidityOperation).ConfigureAwait(false),
                "lifecycle-retain" => await LifecycleTransitionAsync(options, ServiceRequestHandler.LifecycleRetainRevisionOperation).ConfigureAwait(false),
                "provision" => await ProvisionAsync(options).ConfigureAwait(false),
                "unlock" => await UnlockAsync(options, useRecoveryCode: false).ConfigureAwait(false),
                "recover" => await UnlockAsync(options, useRecoveryCode: true).ConfigureAwait(false),
                "lock" => await LockAsync(options).ConfigureAwait(false),
                "workspace-status" => await WorkspaceStatusAsync(options).ConfigureAwait(false),
                "workspace-tree" => await WorkspaceTreeAsync(options).ConfigureAwait(false),
                "workspace-search" => await WorkspaceSearchAsync(options).ConfigureAwait(false),
                "workspace-mkdir" => await WorkspaceMkdirAsync(options).ConfigureAwait(false),
                "workspace-import" => await WorkspaceImportAsync(options).ConfigureAwait(false),
                "workspace-revise" => await WorkspaceReviseAsync(options).ConfigureAwait(false),
                "workspace-read" => await WorkspaceReadAsync(options).ConfigureAwait(false),
                "workspace-rename" => await WorkspaceRenameAsync(options).ConfigureAwait(false),
                "workspace-move" => await WorkspaceMoveAsync(options).ConfigureAwait(false),
                "workspace-copy" => await WorkspaceCopyAsync(options).ConfigureAwait(false),
                "workspace-delete-preview" => await WorkspaceDeletePreviewAsync(options).ConfigureAwait(false),
                "workspace-delete" => await WorkspaceDeleteAsync(options).ConfigureAwait(false),
                "workspace-restore" => await WorkspaceRestoreAsync(options).ConfigureAwait(false),
                "workspace-tombstones" => await WorkspaceTombstonesAsync(options).ConfigureAwait(false),
                "workspace-anchor-create" => await WorkspaceAnchorCreateAsync(options).ConfigureAwait(false),
                "workspace-anchor-list" => await WorkspaceAnchorListAsync(options).ConfigureAwait(false),
                "workspace-purge-preview" => await WorkspacePurgePreviewAsync(options).ConfigureAwait(false),
                "workspace-purge" => await WorkspacePurgeAsync(options).ConfigureAwait(false),
                "workspace-export-preview" => await WorkspaceExportPreviewAsync(options).ConfigureAwait(false),
                "workspace-export" => await WorkspaceExportAsync(options).ConfigureAwait(false),
                "migration-preview" => await MigrationPreviewAsync(options).ConfigureAwait(false),
                "migration-execute" => await MigrationExecuteAsync(options).ConfigureAwait(false),
                "migration-report" => await MigrationReportAsync(options).ConfigureAwait(false),
                "migration-resume" => await MigrationResumeAsync(options).ConfigureAwait(false),
                "migration-purge-preview" => await MigrationPurgePreviewAsync(options).ConfigureAwait(false),
                "migration-purge" => await MigrationPurgeAsync(options).ConfigureAwait(false),
                "migration-purge-resume" => await MigrationPurgeResumeAsync(options).ConfigureAwait(false),
                "migration-export" => await MigrationExportAsync(options).ConfigureAwait(false),
                "backup" => await BackupAsync(options).ConfigureAwait(false),
                "restore" => await RestoreAsync(options, useRecoveryCode: false).ConfigureAwait(false),
                "restore-with-recovery-code" => await RestoreAsync(options, useRecoveryCode: true).ConfigureAwait(false),
                "export" => await ExportAsync(options).ConfigureAwait(false),
                "health" => await OperationsHealthAsync(options).ConfigureAwait(false),
                "audit" => await OperationsAuditAsync(options).ConfigureAwait(false),
                "diagnostics" => await OperationsDiagnosticsAsync(options).ConfigureAwait(false),
                "retention" => await OperationsRetentionAsync(options).ConfigureAwait(false),
                "upgrade" => await UpgradeAsync(options, useRecoveryCode: false).ConfigureAwait(false),
                "upgrade-with-recovery-code" => await UpgradeAsync(options, useRecoveryCode: true).ConfigureAwait(false),
                "rollback" => await RollbackAsync(options, useRecoveryCode: false).ConfigureAwait(false),
                "rollback-with-recovery-code" => await RollbackAsync(options, useRecoveryCode: true).ConfigureAwait(false),
                "grant" => await GrantAsync(options).ConfigureAwait(false),
                "grants" => await ListGrantsAsync(options).ConfigureAwait(false),
                "workspace-share-preview" => await WorkspaceSharePreviewAsync(options).ConfigureAwait(false),
                "workspace-share-narrow" => await WorkspaceShareNarrowAsync(options).ConfigureAwait(false),
                "workspace-share-approve" => await WorkspaceShareApproveAsync(options).ConfigureAwait(false),
                "workspace-share-reject" => await WorkspaceShareRejectAsync(options).ConfigureAwait(false),
                "workspace-share-grants" => await WorkspaceShareGrantsAsync(options).ConfigureAwait(false),
                "workspace-share-revoke" => await WorkspaceShareRevokeAsync(options).ConfigureAwait(false),
                "workspace-context-pack-preview" => await WorkspaceContextPackPreviewAsync(options).ConfigureAwait(false),
                "workspace-context-pack-approve" => await WorkspaceContextPackApproveAsync(options).ConfigureAwait(false),
                "workspace-context-pack-reject" => await WorkspaceContextPackRejectAsync(options).ConfigureAwait(false),
                "workspace-context-pack-grants" => await WorkspaceContextPackGrantsAsync(options).ConfigureAwait(false),
                "workspace-context-pack-revoke" => await WorkspaceContextPackRevokeAsync(options).ConfigureAwait(false),
                "workspace-agent-recall-preview" => await WorkspaceAgentRecallPreviewAsync(options).ConfigureAwait(false),
                "workspace-agent-recall-approve" => await WorkspaceAgentRecallApproveAsync(options).ConfigureAwait(false),
                "workspace-agent-recall-reject" => await WorkspaceAgentRecallRejectAsync(options).ConfigureAwait(false),
                "workspace-agent-recall-grants" => await WorkspaceAgentRecallGrantsAsync(options).ConfigureAwait(false),
                "workspace-agent-recall-revoke" => await WorkspaceAgentRecallRevokeAsync(options).ConfigureAwait(false),
                "collection-set" => await SetCollectionAsync(options).ConfigureAwait(false),
                "collections" => await ListCollectionsAsync(options).ConfigureAwait(false),
                "catalog-preview" => await CatalogPreviewAsync(options).ConfigureAwait(false),
                "catalog-publish" => await CatalogPublishAsync(options).ConfigureAwait(false),
                "catalog-list" => await CatalogListAsync(options).ConfigureAwait(false),
                "catalog-withdraw" => await CatalogWithdrawAsync(options).ConfigureAwait(false),
                "catalog-query" => await CatalogQueryAsync(options).ConfigureAwait(false),
                "agent-catalog-list" => await AgentCatalogListAsync(options).ConfigureAwait(false),
                "agent-search" => await AgentSearchAsync(options).ConfigureAwait(false),
                "agent-collection-view" => await AgentCollectionViewAsync(options).ConfigureAwait(false),
                "request" => await SubmitAccessRequestAsync(options).ConfigureAwait(false),
                "request-status" => await AccessRequestStatusAsync(options).ConfigureAwait(false),
                "requests" => await ListAccessRequestsAsync(options).ConfigureAwait(false),
                "workspace-requests" => await WorkspaceFolderRequestsAsync(options).ConfigureAwait(false),
                "workspace-request-resolve" => await WorkspaceFolderRequestResolveAsync(options).ConfigureAwait(false),
                "request-preview" => await PreviewAccessRequestAsync(options).ConfigureAwait(false),
                "request-approve" => await ApproveAccessRequestAsync(options).ConfigureAwait(false),
                "request-reject" => await RejectAccessRequestAsync(options).ConfigureAwait(false),
                "session" => await SessionAsync(options).ConfigureAwait(false),
                "redeem" => await RedeemAsync(options).ConfigureAwait(false),
                "sessions" => await ListSessionsAsync(options).ConfigureAwait(false),
                "revoke-session" => await RevokeSessionAsync(options).ConfigureAwait(false),
                "authorize" => await AuthorizeAsync(options).ConfigureAwait(false),
                "index-status" => await IndexStatusAsync(options).ConfigureAwait(false),
                "index-rebuild" => await IndexRebuildAsync(options).ConfigureAwait(false),
                "workspace-index-status" => await WorkspacePassageIndexStatusAsync(options).ConfigureAwait(false),
                "workspace-index-rebuild" => await WorkspacePassageIndexRebuildAsync(options).ConfigureAwait(false),
                "workspace-index-anchors" => await WorkspacePassageAnchorsAsync(options).ConfigureAwait(false),
                "recall-apply" => await RecallApplyAsync(options).ConfigureAwait(false),
                "recall-read" => await RecallReadAsync(options).ConfigureAwait(false),
                "purge-preview" => await PurgePreviewAsync(options).ConfigureAwait(false),
                "purge-confirm" => await PurgeConfirmAsync(options).ConfigureAwait(false),
                "purge-resume" => await PurgeResumeAsync(options).ConfigureAwait(false),
                "review-list" => await ReviewListAsync(options).ConfigureAwait(false),
                "review-record" => await ReviewRecordAsync(options).ConfigureAwait(false),
                "job-create" => await JobCreateAsync(options).ConfigureAwait(false),
                "job-start" => await JobStartAsync(options).ConfigureAwait(false),
                "job-cancel" => await JobCancelAsync(options).ConfigureAwait(false),
                "job-status" => await JobStatusAsync(options).ConfigureAwait(false),
                "job-list" => await JobListAsync(options).ConfigureAwait(false),
                "job-ledger" => await JobLedgerAsync(options).ConfigureAwait(false),
                "provider-config" => await ProviderConfigAsync(options).ConfigureAwait(false),
                "provider-status" => await ProviderStatusAsync(options).ConfigureAwait(false),
                "schedule-set" => await ScheduleSetAsync(options).ConfigureAwait(false),
                "schedule-disable" => await ScheduleDisableAsync(options).ConfigureAwait(false),
                "schedule-status" => await ScheduleStatusAsync(options).ConfigureAwait(false),
                "schedule-run" => await ScheduleRunAsync(options).ConfigureAwait(false),
                "migrate" => Migrate(options),
                _ => Usage()
            };
        }
        catch (ArgumentException)
        {
            return Usage();
        }
    }

    private static int Taxonomy(CommandOptions options)
    {
        options.RequireOnly();
        foreach (var definition in CognitiveTaxonomy.Definitions)
        {
            Console.WriteLine($"{definition.Facet}: {definition.Meaning}. {definition.Safeguard}");
        }

        Console.WriteLine("Facets can overlap on a revision-pinned passage; they do not replace kind, provenance, evidence or abstraction level.");
        Console.WriteLine("This command describes the vocabulary; it does not classify, save, review or search passages.");
        return 0;
    }

    // `skills install` fetches one public agent skill pack (SKILL.md) from a
    // GitHub repo's skills/ folder into a project directory. It is local-only:
    // no control pipe, no vault read, no service call. The download must be a
    // UTF-8 skill file whose frontmatter names the requested skill, otherwise
    // nothing is written.
    private static readonly HttpClient SkillsHttpClient = new() { Timeout = TimeSpan.FromSeconds(30) };

    private const int SkillsMaximumFileBytes = 256 * 1024;

    private const string SkillsInstallHelp = "skills install --source github:<owner>/<repo>[@<ref>] --skill <name> --into <dir> [--overwrite true]: install one public agent skill pack (SKILL.md) from that repo's skills/ folder into <dir>/<name>/ (default ref main). Local only: no vault, no pipe, no service. Refuses an existing SKILL.md without --overwrite true; refuses a download that is not a UTF-8 skill file with matching frontmatter.";

    private static async Task<int> SkillsAsync(string[] args)
    {
        if (args.Length == 0 || IsHelp(args[0]) || (args.Length >= 2 && IsHelp(args[1])))
        {
            Console.Error.WriteLine(SkillsInstallHelp);
            return 2;
        }

        if (!string.Equals(args[0], "install", StringComparison.Ordinal))
        {
            Console.Error.WriteLine($"ERROR unknown_command: skills {args[0]} is not a skills command.");
            Console.Error.WriteLine("HINT run `owner skills --help` for the exact inputs.");
            return 2;
        }

        return await SkillsInstallAsync(CommandOptions.Parse(args[1..])).ConfigureAwait(false);
    }

    private static async Task<int> SkillsInstallAsync(CommandOptions options)
    {
        options.RequireOnly("--source", "--skill", "--into", "--overwrite");
        var source = options.Required("--source");
        var skill = options.Required("--skill");
        var into = options.Required("--into");
        var overwrite = options.Optional("--overwrite");
        if (overwrite is not null && !string.Equals(overwrite, "true", StringComparison.Ordinal))
        {
            return Usage();
        }

        if (!TryParseSkillsSource(source, out var owner, out var repo, out var reference) ||
            !IsValidSkillName(skill))
        {
            return Usage();
        }

        string targetFile;
        try
        {
            targetFile = Path.GetFullPath(Path.Combine(into, skill, "SKILL.md"));
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return Usage();
        }

        if (File.Exists(targetFile) && overwrite is null)
        {
            Console.Error.WriteLine($"ERROR skills_target_exists: {targetFile} already exists; pass --overwrite true to replace it.");
            return 3;
        }

        var url = $"https://raw.githubusercontent.com/{owner}/{repo}/{reference}/skills/{skill}/SKILL.md";
        string content;
        try
        {
            content = await DownloadSkillAsync(url).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            Console.Error.WriteLine($"ERROR skills_download_failed: could not fetch {url} ({ex.StatusCode?.ToString() ?? "transport"}).");
            return ex.StatusCode == System.Net.HttpStatusCode.NotFound ? 3 : 1;
        }
        catch (TaskCanceledException)
        {
            Console.Error.WriteLine($"ERROR skills_download_failed: timed out fetching {url}.");
            return 1;
        }
        catch (InvalidDataException)
        {
            Console.Error.WriteLine($"ERROR skills_source_invalid: {url} is not a usable UTF-8 skill file.");
            return 3;
        }

        if (!HasMatchingSkillFrontmatter(content, skill))
        {
            Console.Error.WriteLine($"ERROR skills_source_invalid: {url} is not a skill file named '{skill}'.");
            return 3;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(targetFile)!);
            await File.WriteAllTextAsync(targetFile, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            Console.Error.WriteLine($"ERROR skills_write_failed: could not write {targetFile} ({ex.GetType().Name}).");
            return 4;
        }

        Console.WriteLine($"Installed skill '{skill}' from github:{owner}/{repo}@{reference} to {targetFile} ({content.Length} chars).");
        return 0;
    }

    private static bool TryParseSkillsSource(string source, out string owner, out string repo, out string reference)
    {
        owner = string.Empty;
        repo = string.Empty;
        reference = "main";
        const string prefix = "github:";
        if (!source.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        var remainder = source[prefix.Length..];
        var atIndex = remainder.IndexOf('@');
        if (atIndex >= 0)
        {
            reference = remainder[(atIndex + 1)..];
            remainder = remainder[..atIndex];
            if (!IsSkillsPathSegment(reference))
            {
                return false;
            }
        }

        var slashIndex = remainder.IndexOf('/');
        if (slashIndex <= 0 || slashIndex == remainder.Length - 1 || remainder.IndexOf('/', slashIndex + 1) >= 0)
        {
            return false;
        }

        owner = remainder[..slashIndex];
        repo = remainder[(slashIndex + 1)..];
        return IsSkillsPathSegment(owner) && IsSkillsPathSegment(repo);
    }

    private static bool IsSkillsPathSegment(string value) =>
        value.Length is > 0 and <= 64 && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '.' or '-');

    private static bool IsValidSkillName(string value) =>
        value.Length is > 0 and <= 64 &&
        char.IsAsciiLetterLower(value[0]) &&
        value.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-');

    private static async Task<string> DownloadSkillAsync(string url)
    {
        using var response = await SkillsHttpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            throw new HttpRequestException("Skill file not found.", null, response.StatusCode);
        }

        response.EnsureSuccessStatusCode();
        using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        var total = 0;
        int read;
        while ((read = await stream.ReadAsync(chunk).ConfigureAwait(false)) > 0)
        {
            total += read;
            if (total > SkillsMaximumFileBytes)
            {
                throw new InvalidDataException("Skill file exceeds the size cap.");
            }

            buffer.Write(chunk, 0, read);
        }

        try
        {
            return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(buffer.ToArray());
        }
        catch (DecoderFallbackException ex)
        {
            throw new InvalidDataException("Skill file is not valid UTF-8.", ex);
        }
    }

    private static bool HasMatchingSkillFrontmatter(string content, string skill)
    {
        var lines = content.Split('\n');
        if (lines.Length < 3 || !string.Equals(lines[0].Trim(), "---", StringComparison.Ordinal))
        {
            return false;
        }

        var named = false;
        for (var index = 1; index < lines.Length && index <= 20; index++)
        {
            var line = lines[index].Trim();
            if (string.Equals(line, "---", StringComparison.Ordinal))
            {
                return named;
            }

            if (string.Equals(line, "name: " + skill, StringComparison.Ordinal))
            {
                named = true;
            }
        }

        return false;
    }

    private static async Task<int> StatusAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(
            ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerStatusOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "running"))
        {
            WriteServiceError(result);
            return 3;
        }

        var vaultState = result.Reply.TryGetProperty("vaultState", out var state) ? state.GetString() : null;
        var formatState = result.Reply.TryGetProperty("vaultFormat", out var format) && format.ValueKind == JsonValueKind.Object
            ? JsonText(format, "state") ?? "unknown"
            : "unknown";
        var rollbackAvailable = result.Reply.TryGetProperty("vaultFormat", out var rollbackFormat) &&
            rollbackFormat.ValueKind == JsonValueKind.Object &&
            rollbackFormat.TryGetProperty("rollbackAvailable", out var rollbackFlag) &&
            rollbackFlag.ValueKind == JsonValueKind.True;
        Console.WriteLine($"SERVICE running; vault={vaultState ?? "unknown"}; format={formatState}; rollback={(rollbackAvailable ? "available" : "none")}; token issuance is owner-only; agent redemption uses the agent channel");
        return 0;
    }

    private static async Task<int> ReadAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--output-file");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        var outputFile = options.Optional("--output-file");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(
            controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, "resource.read", resourceId)).ConfigureAwait(false);
        if (!result.Success)
        {
            WriteServiceError(result);
            return 3;
        }

        if (!HasStatus(result.Reply, "content") ||
            !result.Reply.TryGetProperty("contentBase64", out var content) ||
            content.ValueKind != JsonValueKind.String)
        {
            WriteServiceError(result);
            return 4;
        }

        var bytes = Convert.FromBase64String(content.GetString() ?? string.Empty);
        try
        {
            if (outputFile is null)
            {
                var output = Console.OpenStandardOutput();
                await output.WriteAsync(bytes).ConfigureAwait(false);
                await output.FlushAsync().ConfigureAwait(false);
            }
            else
            {
                await using var output = new FileStream(outputFile, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                await output.WriteAsync(bytes).ConfigureAwait(false);
                await output.FlushAsync().ConfigureAwait(false);
                Console.WriteLine($"READ content bytes={bytes.Length}");
            }

            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    /// <summary>
    /// S12-T2 the owner workspace persistence surface: status, tree, folder
    /// creation, original-byte import, revision-gated revise and exact
    /// revision read. Every command goes through the running service because
    /// only the service's unlocked lease holds the data key; the CLI never
    /// opens a workspace file, decrypts nothing and keeps no private state.
    /// </summary>
    private static async Task<int> WorkspaceStatusAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(
            ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerWorkspaceStatusOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace") || !TryWorkspaceObject(result.Reply, "workspaceStatus", out var status))
        {
            WriteServiceError(result);
            return 4;
        }

        Console.WriteLine($"WORKSPACE state={DisplayText(status, "state")} format={DisplayText(status, "formatVersion")} schema={DisplayText(status, "metadataSchemaVersion")} revision={DisplayText(status, "revision")} root={DisplayText(status, "rootId")} folders={DisplayText(status, "folders")} files={DisplayText(status, "files")} revisions={DisplayText(status, "contentRevisions")} deleted={DisplayText(status, "deleted")} purged={DisplayText(status, "purged")}");
        return 0;
    }

    private static async Task<int> WorkspaceTreeAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(
            ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerWorkspaceTreeOperation)).ConfigureAwait(false);
        if (!result.Success || (!HasStatus(result.Reply, "workspace") && !HasStatus(result.Reply, "workspace_empty")))
        {
            WriteServiceError(result);
            return 4;
        }

        if (HasStatus(result.Reply, "workspace_empty"))
        {
            Console.WriteLine("WORKSPACE empty");
            return 0;
        }

        if (!TryWorkspaceObject(result.Reply, "workspaceTree", out var tree) ||
            !tree.TryGetProperty("nodes", out var nodes) || nodes.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 4;
        }

        foreach (var node in nodes.EnumerateArray())
        {
            var isFile = string.Equals(JsonValueText(node, "kind"), "file", StringComparison.Ordinal);
            // The name is printed as its JSON string so a logical name that
            // contains whitespace or a control character stays one readable
            // record instead of breaking the line format.
            var line = $"{(isFile ? "FILE" : "FOLDER")} id={DisplayText(node, "id")} parent={DisplayText(node, "parentId")} " +
                $"name={JsonSerializer.Serialize(GetWorkspaceName(node))} revision={DisplayText(node, "revision")}";
            if (isFile)
            {
                line += " contentRevision=" + DisplayText(node, "contentRevision");
                if (node.TryGetProperty("revisions", out var revisions) && revisions.ValueKind == JsonValueKind.Array && revisions.GetArrayLength() > 0)
                {
                    var latest = revisions[revisions.GetArrayLength() - 1];
                    line += $" bytes={DisplayText(latest, "length")} sha256={DisplayText(latest, "sha256")} revisions={revisions.GetArrayLength().ToString(CultureInfo.InvariantCulture)}";
                }
            }

            Console.WriteLine(line);
        }

        Console.WriteLine($"WORKSPACE revision={DisplayText(tree, "revision")} nodes={nodes.GetArrayLength().ToString(CultureInfo.InvariantCulture)}");
        return 0;
    }
    private static async Task<int> WorkspaceSearchAsync(CommandOptions options)
    {
        if (options.Optional("--hybrid") is { } hybridText)
        {
            if (!bool.TryParse(hybridText, out var hybrid))
            {
                return Usage();
            }

            if (hybrid)
            {
                return await WorkspaceHybridSearchAsync(options).ConfigureAwait(false);
            }
        }

        options.RequireOnly("--control-pipe", "--query", "--folder-id", "--format", "--hybrid");
        var controlPipe = ControlPipe(options);
        var query = options.Required("--query");
        var folderId = options.Optional("--folder-id");
        var format = options.Optional("--format") ?? "text";
        if (string.IsNullOrWhiteSpace(query) ||
            (!string.Equals(format, "text", StringComparison.OrdinalIgnoreCase) &&
             !string.Equals(format, "json", StringComparison.OrdinalIgnoreCase)))
        {
            return Usage();
        }

        var initial = await ReadWorkspaceSearchTreeAsync(controlPipe).ConfigureAwait(false);
        if (!initial.Success)
        {
            WriteServiceError(initial.Response);
            return 4;
        }

        if (initial.Snapshot is null)
        {
            if (folderId is not null)
            {
                Console.Error.WriteLine("ERROR workspace_folder_not_found: the selected folder is not in the live workspace tree.");
                return 3;
            }

            WriteWorkspaceSearchResults(query, 0, null, [], format);
            return 0;
        }

        var tree = initial.Snapshot;
        Dictionary<string, string> paths;
        try
        {
            paths = WorkspaceSearch.BuildPaths(tree.RootId, tree.Nodes);
        }
        catch (InvalidDataException)
        {
            Console.Error.WriteLine("ERROR workspace_tree_invalid: the committed workspace tree could not be resolved.");
            return 4;
        }

        string? folderPath = null;
        if (folderId is not null)
        {
            var folder = tree.Nodes.FirstOrDefault(node => string.Equals(node.Id, folderId, StringComparison.Ordinal));
            if (folder is null)
            {
                Console.Error.WriteLine("ERROR workspace_folder_not_found: the selected folder is not in the live workspace tree.");
                return 3;
            }

            if (folder.Kind != WorkspaceNodeKind.Folder)
            {
                Console.Error.WriteLine("ERROR workspace_filter_not_folder: --folder-id must identify a live folder.");
                return 3;
            }

            folderPath = paths[folder.Id];
        }

        var files = new List<(WorkspaceNodeInfo Node, string Path)>();
        foreach (var node in tree.Nodes)
        {
            if (node.Kind != WorkspaceNodeKind.File || !paths.TryGetValue(node.Id, out var path))
            {
                continue;
            }

            if (folderPath is not null &&
                folderPath.Length > 0 &&
                !(path.StartsWith(folderPath, StringComparison.Ordinal) &&
                  path.Length > folderPath.Length &&
                  path[folderPath.Length] == '/'))
            {
                continue;
            }

            files.Add((node, path));
        }

        var hits = new List<WorkspaceSearchHit>();
        foreach (var (node, path) in files)
        {
            var descriptor = node.Revisions.FirstOrDefault(revision => revision.Revision == node.ContentRevision);
            if (descriptor is null || node.ContentRevision < 1)
            {
                Console.Error.WriteLine("ERROR workspace_search_snapshot_changed: a file has no current content revision in the tree snapshot.");
                return 4;
            }

            var read = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(
                    ServiceRequestHandler.CurrentProtocolVersion,
                    ServiceRequestHandler.OwnerWorkspaceFileReadOperation,
                    node.Id,
                    WorkspaceContentRevision: node.ContentRevision)).ConfigureAwait(false);
            if (!read.Success || !HasStatus(read.Reply, "content") ||
                !TryWorkspaceObject(read.Reply, "workspaceFile", out var fileInfo) ||
                !read.Reply.TryGetProperty("contentBase64", out var contentValue) ||
                contentValue.ValueKind != JsonValueKind.String)
            {
                WriteServiceError(read);
                return 4;
            }

            byte[] content;
            try
            {
                content = Convert.FromBase64String(contentValue.GetString() ?? string.Empty);
            }
            catch (FormatException)
            {
                Console.Error.WriteLine("ERROR service_protocol_error: the workspace read did not contain valid encoded bytes.");
                return 4;
            }

            try
            {
                if (!long.TryParse(JsonValueText(fileInfo, "revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var readRevision) ||
                    !long.TryParse(JsonValueText(fileInfo, "length"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var readLength) ||
                    !string.Equals(JsonValueText(fileInfo, "sha256"), descriptor.Sha256, StringComparison.OrdinalIgnoreCase) ||
                    readRevision != node.ContentRevision ||
                    readLength != descriptor.Length ||
                    content.LongLength != descriptor.Length)
                {
                    Console.Error.WriteLine("ERROR workspace_search_snapshot_changed: file content no longer matches the committed search snapshot.");
                    return 4;
                }

                hits.AddRange(WorkspaceSearch.SearchFile(query, node, path, descriptor.Sha256, content));
            }
            finally
            {
                if (content.Length > 0)
                {
                    CryptographicOperations.ZeroMemory(content);
                }
            }
        }

        var current = await ReadWorkspaceSearchTreeAsync(controlPipe).ConfigureAwait(false);
        if (!current.Success)
        {
            WriteServiceError(current.Response);
            return 4;
        }

        if (current.Snapshot is null || current.Snapshot.Revision != tree.Revision)
        {
            Console.Error.WriteLine("ERROR workspace_search_snapshot_changed: the workspace tree changed while the search was running.");
            return 4;
        }

        var currentNodes = current.Snapshot.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        Dictionary<string, string> currentPaths;
        try
        {
            currentPaths = WorkspaceSearch.BuildPaths(current.Snapshot.RootId, current.Snapshot.Nodes);
        }
        catch (InvalidDataException)
        {
            Console.Error.WriteLine("ERROR workspace_tree_invalid: the committed workspace tree could not be resolved.");
            return 4;
        }

        foreach (var (node, path) in files)
        {
            if (!currentNodes.TryGetValue(node.Id, out var currentNode) ||
                !currentPaths.TryGetValue(node.Id, out var currentPath) ||
                currentNode.Kind != WorkspaceNodeKind.File ||
                currentNode.ContentRevision != node.ContentRevision ||
                !string.Equals(currentNode.Name, node.Name, StringComparison.Ordinal) ||
                !string.Equals(currentNode.ParentId, node.ParentId, StringComparison.Ordinal) ||
                !string.Equals(path, currentPath, StringComparison.Ordinal))
            {
                Console.Error.WriteLine("ERROR workspace_search_snapshot_changed: a searched file changed during the search.");
                return 4;
            }
        }

        WorkspaceSearch.Rank(hits);
        WriteWorkspaceSearchResults(query, tree.Revision, folderId, hits, format);
        return 0;
    }

    private static async Task<(bool Success, WorkspaceSnapshot? Snapshot, (bool Success, JsonElement Reply) Response)>
        ReadWorkspaceSearchTreeAsync(string controlPipe)
    {
        var response = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerWorkspaceTreeOperation))
            .ConfigureAwait(false);
        if (!response.Success ||
            (!HasStatus(response.Reply, "workspace") && !HasStatus(response.Reply, "workspace_empty")))
        {
            return (false, null, response);
        }

        if (HasStatus(response.Reply, "workspace_empty"))
        {
            return (true, null, response);
        }

        try
        {
            if (!TryWorkspaceObject(response.Reply, "workspaceTree", out var treeElement))
            {
                return (false, null, response);
            }

            var wire = treeElement.Deserialize<WorkspaceTreeWire>(JsonOptions);
            if (wire is null || wire.Nodes is null || string.IsNullOrWhiteSpace(wire.RootId))
            {
                return (false, null, response);
            }

            var nodes = new WorkspaceNodeInfo[wire.Nodes.Length];
            for (var index = 0; index < wire.Nodes.Length; index++)
            {
                var node = wire.Nodes[index];
                var kind = node.Kind switch
                {
                    WorkspaceNodeKinds.Folder => WorkspaceNodeKind.Folder,
                    WorkspaceNodeKinds.File => WorkspaceNodeKind.File,
                    _ => (WorkspaceNodeKind)0,
                };
                if (kind == 0 || node.Revisions is null)
                {
                    return (false, null, response);
                }

                nodes[index] = new WorkspaceNodeInfo(
                    node.Id,
                    kind,
                    node.ParentId,
                    node.Name,
                    node.Revision,
                    node.ContentRevision,
                    node.Revisions.Select(revision =>
                        new WorkspaceContentRevisionInfo(revision.Revision, revision.Length, revision.Sha256)).ToArray());
            }

            return (true, new WorkspaceSnapshot(
                wire.WorkspaceId,
                wire.FormatVersion,
                wire.MetadataSchemaVersion,
                wire.Revision,
                wire.RootId,
                nodes), response);
        }
        catch (JsonException)
        {
            return (false, null, response);
        }
    }

    private static void WriteWorkspaceSearchResults(
        string query,
        long workspaceRevision,
        string? folderId,
        List<WorkspaceSearchHit> hits,
        string format)
    {
        if (string.Equals(format, "json", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                query,
                workspaceRevision,
                folderId,
                total = hits.Count,
                hits,
            }, JsonOptions));
            return;
        }

        Console.WriteLine(
            $"SEARCH query={JsonSerializer.Serialize(query)} workspaceRevision={workspaceRevision.ToString(CultureInfo.InvariantCulture)} " +
            $"folderId={JsonSerializer.Serialize(folderId)} total={hits.Count.ToString(CultureInfo.InvariantCulture)}");
        for (var index = 0; index < hits.Count; index++)
        {
            var hit = hits[index];
            var location = hit.ByteOffset is { } offset && hit.ByteLength is { } length
                ? $"line={hit.Line?.ToString(CultureInfo.InvariantCulture)} byteOffset={offset.ToString(CultureInfo.InvariantCulture)} " +
                  $"byteLength={length.ToString(CultureInfo.InvariantCulture)} anchorSha256={hit.AnchorSha256}"
                : "location=metadata";
            Console.WriteLine(
                $"HIT rank={(index + 1).ToString(CultureInfo.InvariantCulture)} fileId={hit.FileId} " +
                $"path={JsonSerializer.Serialize(hit.Path)} revision={hit.ContentRevision.ToString(CultureInfo.InvariantCulture)} " +
                $"fileSha256={hit.FileSha256} field={hit.Field} {location} evidence={JsonSerializer.Serialize(hit.Evidence ?? query)}");
        }
    }

    /// <summary>
    /// S15-T3 owner hybrid search: the service is the ranking authority, so the
    /// CLI only sends the filters and renders the answered page. Literal
    /// evidence keeps its exact byte anchor and its channel; a semantic
    /// neighbour carries its local-model similarity as diagnostic evidence
    /// only, never as an approved threshold.
    /// </summary>
    private static async Task<int> WorkspaceHybridSearchAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--query", "--folder-id", "--format", "--hybrid",
            "--field", "--current", "--content-date-from", "--content-date-to",
            "--offset", "--limit", "--model-directory", "--purpose", "--include-archived",
            "--open-rank", "--open-browser");
        var controlPipe = ControlPipe(options);
        var query = options.Required("--query");
        var folderId = options.Optional("--folder-id");
        var field = options.Optional("--field");
        var current = options.Optional("--current");
        var dateFromText = options.Optional("--content-date-from");
        var dateToText = options.Optional("--content-date-to");
        var modelDirectory = options.Optional("--model-directory");
        var purpose = options.Optional("--purpose");
        var openRank = (int?)null;
        if (options.Optional("--open-rank") is { } openRankText)
        {
            if (!int.TryParse(openRankText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedOpenRank) ||
                parsedOpenRank < 1)
            {
                return Usage();
            }

            openRank = parsedOpenRank;
        }
        var openBrowser = true;
        if (options.Optional("--open-browser") is { } openBrowserText &&
            (!bool.TryParse(openBrowserText, out openBrowser) || openRank is null))
        {
            return Usage();
        }
        var includeArchived = false;
        if (options.Optional("--include-archived") is { } includeArchivedText &&
            !bool.TryParse(includeArchivedText, out includeArchived))
        {
            return Usage();
        }
        var format = options.Optional("--format") ?? "text";
        var offset = 0;
        var limit = WorkspaceHybridSearchService.DefaultLimit;
        if (string.IsNullOrWhiteSpace(query) ||
            query.Length > WorkspaceHybridSearchService.MaximumQueryChars ||
            (options.Optional("--offset") is { } offsetText &&
             !int.TryParse(offsetText, NumberStyles.Integer, CultureInfo.InvariantCulture, out offset)) ||
            (options.Optional("--limit") is { } limitText &&
             !int.TryParse(limitText, NumberStyles.Integer, CultureInfo.InvariantCulture, out limit)) ||
            offset < 0 || limit is < 1 or > WorkspaceHybridSearchService.MaximumLimit ||
            !WorkspaceHybridSearchFields.IsKnown(field) ||
            !WorkspaceHybridSearchCurrent.IsKnown(current) ||
            !WorkspaceRecallPurposes.IsKnown(purpose) ||
            (includeArchived && purpose is null) ||
            !TryParseSearchDate(dateFromText, out var dateFrom) ||
            !TryParseSearchDate(dateToText, out var dateTo) ||
            (dateFrom is { } from && dateTo is { } to && from > to) ||
            (!string.Equals(format, "text", StringComparison.OrdinalIgnoreCase) &&
             !string.Equals(format, "json", StringComparison.OrdinalIgnoreCase)))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(
            controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceHybridSearchOperation,
                Query: query,
                SearchOffset: offset,
                SearchLimit: limit,
                SearchCurrent: current,
                WorkspaceModelDirectory: modelDirectory,
                WorkspaceSearchFolderId: folderId,
                WorkspaceSearchField: field,
                WorkspaceSearchDateFrom: dateFromText,
                WorkspaceSearchDateTo: dateToText,
                Purpose: purpose,
                IncludeArchived: includeArchived)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_hybrid_search") ||
            !result.Reply.TryGetProperty("workspaceHybridSearch", out var page) ||
            page.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        WriteWorkspaceHybridSearchResults(page, format);
        return openRank is { } rank
            ? await OpenWorkspaceHybridHitAsync(page, rank, controlPipe, openBrowser).ConfigureAwait(false)
            : 0;
    }

    private static async Task<int> OpenWorkspaceHybridHitAsync(
        JsonElement page,
        int rank,
        string controlPipe,
        bool openBrowser)
    {
        if (!page.TryGetProperty("hits", out var hits) || hits.ValueKind != JsonValueKind.Array)
        {
            Console.Error.WriteLine("ERROR workspace_search_open_unavailable: the selected search page has no hits.");
            return 3;
        }

        JsonElement selected = default;
        foreach (var hit in hits.EnumerateArray())
        {
            if (hit.TryGetProperty("rank", out var rankValue) &&
                rankValue.TryGetInt32(out var hitRank) &&
                hitRank == rank)
            {
                selected = hit;
                break;
            }
        }

        if (selected.ValueKind != JsonValueKind.Object)
        {
            Console.Error.WriteLine(
                "ERROR workspace_search_open_rank_unavailable: select a rank present on the returned page; adjust --offset or --limit.");
            return 3;
        }

        if (selected.TryGetProperty("stale", out var staleValue) &&
            staleValue.ValueKind == JsonValueKind.True)
        {
            Console.Error.WriteLine("ERROR workspace_search_open_stale: the selected result is a retained historical revision.");
            return 3;
        }

        var fileId = JsonValueText(selected, "fileId");
        if (string.IsNullOrWhiteSpace(fileId) ||
            !selected.TryGetProperty("contentRevision", out var revisionValue) ||
            !revisionValue.TryGetInt64(out var revision) || revision < 1)
        {
            Console.Error.WriteLine("ERROR workspace_search_open_unavailable: the selected result has no exact source revision.");
            return 3;
        }

        var openArguments = new List<string>
        {
            fileId,
            "--control-pipe", controlPipe,
            "--revision", revision.ToString(CultureInfo.InvariantCulture),
        };
        var offset = 0L;
        var hasOffset = selected.TryGetProperty("byteOffset", out var offsetValue) &&
            offsetValue.ValueKind == JsonValueKind.Number &&
            offsetValue.TryGetInt64(out offset);
        var length = 0L;
        var hasLength = selected.TryGetProperty("byteLength", out var lengthValue) &&
            lengthValue.ValueKind == JsonValueKind.Number &&
            lengthValue.TryGetInt64(out length);
        if (hasOffset || hasLength)
        {
            var anchorSha256 = JsonValueText(selected, "anchorSha256");
            if (!hasOffset || !hasLength || offset < 0 || length < 1 || !IsSha256(anchorSha256))
            {
                Console.Error.WriteLine("ERROR workspace_search_open_anchor_invalid: the selected result has an incomplete source anchor.");
                return 3;
            }

            openArguments.Add("--anchor-offset");
            openArguments.Add(offset.ToString(CultureInfo.InvariantCulture));
            openArguments.Add("--anchor-length");
            openArguments.Add(length.ToString(CultureInfo.InvariantCulture));
            openArguments.Add("--anchor-sha256");
            openArguments.Add(anchorSha256);
        }

        if (!openBrowser)
        {
            openArguments.Add("--no-browser");
        }

        return await RunOpenAsync(openArguments.ToArray()).ConfigureAwait(false);
    }

    private static void WriteWorkspaceHybridSearchResults(JsonElement page, string format)
    {
        if (string.Equals(format, "json", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine(JsonSerializer.Serialize(page, JsonOptions));
            return;
        }

        var rankedEvidenceCount = page.TryGetProperty("rankedEvidence", out var rankedEvidence) &&
            rankedEvidence.ValueKind == JsonValueKind.Array
            ? rankedEvidence.GetArrayLength().ToString(CultureInfo.InvariantCulture)
            : "0";
        Console.WriteLine(
            $"HYBRID_SEARCH query={JsonSerializer.Serialize(JsonValueText(page, "query"))} " +
            $"workspaceRevision={JsonValueText(page, "workspaceRevision")} " +
            $"folderId={JsonSerializer.Serialize(JsonValueText(page, "folderId"))} " +
            $"field={JsonSerializer.Serialize(JsonValueText(page, "field"))} " +
            $"current={JsonValueText(page, "current")} " +
            $"contentDateFrom={JsonSerializer.Serialize(JsonValueText(page, "contentDateFrom"))} " +
            $"contentDateTo={JsonSerializer.Serialize(JsonValueText(page, "contentDateTo"))} total={JsonValueText(page, "total")} " +
            $"literalTotal={JsonValueText(page, "literalTotal")} " +
            $"semanticCandidateTotal={JsonValueText(page, "semanticCandidateTotal")} " +
            $"relationCandidateCount={JsonValueText(page, "relationCandidateCount")} " +
            $"relationExpansionBoundReached={JsonFlagText(page, "relationExpansionBoundReached")} " +
            $"rankedEvidenceCount={rankedEvidenceCount} " +
            $"offset={JsonValueText(page, "offset")} limit={JsonValueText(page, "limit")} " +
            $"hasMore={JsonFlagText(page, "hasMore")} semanticStatus={JsonValueText(page, "semanticStatus")} " +
            $"modelRevision={JsonSerializer.Serialize(JsonValueText(page, "modelRevision"))} " +
            $"vectorDimensions={JsonValueText(page, "vectorDimensions")}");
        WriteWorkspaceRecallSummary(page);
        if (!page.TryGetProperty("hits", out var hits) || hits.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var hit in hits.EnumerateArray())
        {
            WriteWorkspaceHybridHit(hit);
        }
        if (page.TryGetProperty("rankedEvidence", out var rankedEvidenceEntries) &&
            rankedEvidenceEntries.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in rankedEvidenceEntries.EnumerateArray())
            {
                Console.WriteLine(
                    $"RANKED_EVIDENCE rank={JsonValueText(entry, "rank")} " +
                    $"fileId={JsonValueText(entry, "fileId")} " +
                    $"path={JsonSerializer.Serialize(JsonValueText(entry, "path"))} " +
                    $"revision={JsonValueText(entry, "contentRevision")} " +
                    $"class={JsonValueText(entry, "evidenceClass")} " +
                    $"reasons={JsonSerializer.Serialize(entry.GetProperty("reasons"))} " +
                    $"directRank={(entry.TryGetProperty("directRank", out var directRank) && directRank.ValueKind != JsonValueKind.Null ? JsonValueText(entry, "directRank") : "-")} " +
                    $"relationPath={JsonSerializer.Serialize(entry.GetProperty("relationPath"))}");
            }
        }
        if (page.TryGetProperty("relationCandidates", out var relationCandidates) &&
            relationCandidates.ValueKind == JsonValueKind.Array)
        {
            foreach (var candidate in relationCandidates.EnumerateArray())
            {
                Console.WriteLine(
                    $"RELATION_CANDIDATE fileId={JsonValueText(candidate, "fileId")} " +
                    $"path={JsonSerializer.Serialize(JsonValueText(candidate, "path"))} " +
                    $"revision={JsonValueText(candidate, "contentRevision")} " +
                    $"isCurrent={JsonFlagText(candidate, "isCurrent")}");
            }
        }
    }
    private static void WriteWorkspaceRecallSummary(JsonElement page)
    {
        if (!page.TryGetProperty("recall", out var recall) || recall.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        Console.WriteLine(
            $"RECALL purpose={JsonValueText(recall, "purpose")} " +
            $"selectionReason={JsonSerializer.Serialize(JsonValueText(recall, "selectionReason"))} " +
            $"totalRegions={JsonValueText(recall, "totalRegions")} offset={JsonValueText(recall, "offset")} " +
            $"limit={JsonValueText(recall, "limit")} hasMore={JsonFlagText(recall, "hasMore")} " +
            $"includeArchived={JsonFlagText(recall, "includeArchived")}");
        if (!recall.TryGetProperty("regions", out var regions) || regions.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var region in regions.EnumerateArray())
        {
            Console.WriteLine(
                $"REGION fileId={JsonValueText(region, "fileId")} " +
                $"path={JsonSerializer.Serialize(JsonValueText(region, "path"))} " +
                $"revision={JsonValueText(region, "contentRevision")} stale={JsonFlagText(region, "stale")} " +
                $"total={JsonValueText(region, "total")} literalTotal={JsonValueText(region, "literalTotal")} " +
                $"semanticCandidateTotal={JsonValueText(region, "semanticCandidateTotal")} " +
                $"representativeRank={JsonValueText(region, "representativeRank")} " +
                $"selectionReasons={JsonSerializer.Serialize(region.GetProperty("selectionReasons"))}");
            if (region.TryGetProperty("representative", out var representative) &&
                representative.ValueKind == JsonValueKind.Object)
            {
                WriteWorkspaceHybridHit(representative);
            }
        }
    }

    private static void WriteWorkspaceHybridHit(JsonElement hit)
    {
        var location = hit.TryGetProperty("byteOffset", out var offsetValue) &&
            offsetValue.ValueKind == JsonValueKind.Number &&
            hit.TryGetProperty("byteLength", out var lengthValue) &&
            lengthValue.ValueKind == JsonValueKind.Number
            ? $"byteOffset={offsetValue.GetInt64().ToString(CultureInfo.InvariantCulture)} " +
              $"byteLength={lengthValue.GetInt64().ToString(CultureInfo.InvariantCulture)} " +
              $"anchorSha256={JsonValueText(hit, "anchorSha256")} " +
              $"anchorKind={JsonSerializer.Serialize(JsonValueText(hit, "anchorKind"))}"
            : "location=metadata";
        var channels = hit.TryGetProperty("channels", out var channelValues) &&
            channelValues.ValueKind == JsonValueKind.Array
            ? string.Join(",", channelValues.EnumerateArray().Select(value => value.GetString()))
            : string.Empty;
        var similarity = hit.TryGetProperty("similarity", out var similarityValue) &&
            similarityValue.ValueKind == JsonValueKind.Number
            ? similarityValue.GetDouble().ToString("F4", CultureInfo.InvariantCulture)
            : "none";
        Console.WriteLine(
            $"HIT rank={JsonValueText(hit, "rank")} fileId={JsonValueText(hit, "fileId")} " +
            $"path={JsonSerializer.Serialize(JsonValueText(hit, "path"))} " +
            $"revision={JsonValueText(hit, "contentRevision")} " +
            $"fileSha256={JsonValueText(hit, "fileSha256")} field={JsonValueText(hit, "field")} " +
            $"channels={channels} evidenceClass={JsonValueText(hit, "evidenceClass")} " +
            $"stale={JsonFlagText(hit, "stale")} " +
            $"line={JsonValueText(hit, "line")} {location} similarity={similarity} " +
            $"evidence={JsonSerializer.Serialize(JsonValueText(hit, "evidence"))}");
        if (hit.TryGetProperty("recall", out var recall) && recall.ValueKind == JsonValueKind.Object)
        {
            Console.WriteLine(
                $"RECALL_HIT evidenceStatus={JsonValueText(recall, "purposeEvidenceStatus")} " +
                $"selectionReasons={JsonSerializer.Serialize(recall.GetProperty("selectionReasons"))}");
            if (recall.TryGetProperty("annotations", out var annotations) &&
                annotations.ValueKind == JsonValueKind.Array)
            {
                foreach (var annotation in annotations.EnumerateArray())
                {
                    Console.WriteLine("COGNITIVE_ANNOTATION " + JsonSerializer.Serialize(annotation, JsonOptions));
                }
            }
        }
    }

    private static bool TryParseSearchDate(string? value, out DateOnly? date)
    {
        date = null;
        if (value is null)
        {
            return true;
        }

        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            date = parsed;
            return true;
        }

        return false;
    }

    private static async Task<int> WorkspaceMkdirAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--parent-id", "--name", "--expected-tree-revision");
        var controlPipe = ControlPipe(options);
        var parentId = options.Required("--parent-id");
        var name = options.Required("--name");
        if (!TryParseRevision(options, "--expected-tree-revision", out var expectedTreeRevision))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceFolderCreateOperation,
                WorkspaceParentId: parentId,
                WorkspaceName: name,
                WorkspaceTreeRevision: expectedTreeRevision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_mutated") ||
            !TryWorkspaceObject(result.Reply, "workspaceMutation", out var mutation))
        {
            WriteServiceError(result);
            return 4;
        }

        Console.WriteLine($"MKDIR id={DisplayText(mutation, "nodeId")} revision={DisplayText(mutation, "workspaceRevision")} nodeRevision={DisplayText(mutation, "nodeRevision")}");
        return 0;
    }

    private static async Task<int> WorkspaceImportAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--parent-id", "--name", "--input-file", "--expected-tree-revision");
        var controlPipe = ControlPipe(options);
        var parentId = options.Required("--parent-id");
        var inputPath = options.Required("--input-file");
        if (!TryParseRevision(options, "--expected-tree-revision", out var expectedTreeRevision))
        {
            return Usage();
        }

        var content = await ReadWorkspaceInputAsync(inputPath).ConfigureAwait(false);
        try
        {
            if (content is null)
            {
                return 4;
            }

            // The logical name defaults to the source file name; a name the
            // service cannot represent as a valid Unicode scalar sequence is
            // refused there, never silently renamed here.
            var name = options.Optional("--name") ?? Path.GetFileName(inputPath);
            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(
                    ServiceRequestHandler.CurrentProtocolVersion,
                    ServiceRequestHandler.OwnerWorkspaceFileCreateOperation,
                    ContentBase64: Convert.ToBase64String(content),
                    WorkspaceParentId: parentId,
                    WorkspaceName: name,
                    WorkspaceTreeRevision: expectedTreeRevision)).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "workspace_mutated") ||
                !TryWorkspaceObject(result.Reply, "workspaceMutation", out var mutation))
            {
                WriteServiceError(result);
                return 4;
            }

            Console.WriteLine($"IMPORT id={DisplayText(mutation, "nodeId")} revision={DisplayText(mutation, "workspaceRevision")} contentRevision={DisplayText(mutation, "contentRevision")} bytes={DisplayText(mutation, "length")} sha256={DisplayText(mutation, "sha256")}");
            return 0;
        }
        finally
        {
            if (content is { Length: > 0 })
            {
                CryptographicOperations.ZeroMemory(content);
            }
        }
    }

    private static async Task<int> WorkspaceReviseAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--file-id", "--input-file", "--expected-content-revision");
        var controlPipe = ControlPipe(options);
        var fileId = options.Required("--file-id");
        var inputPath = options.Required("--input-file");
        if (!TryParseRevision(options, "--expected-content-revision", out var expectedContentRevision) ||
            expectedContentRevision < 1)
        {
            return Usage();
        }

        var content = await ReadWorkspaceInputAsync(inputPath).ConfigureAwait(false);
        try
        {
            if (content is null)
            {
                return 4;
            }

            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(
                    ServiceRequestHandler.CurrentProtocolVersion,
                    ServiceRequestHandler.OwnerWorkspaceFileReviseOperation,
                    fileId,
                    ContentBase64: Convert.ToBase64String(content),
                    WorkspaceContentRevision: expectedContentRevision)).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "workspace_mutated") ||
                !TryWorkspaceObject(result.Reply, "workspaceMutation", out var mutation))
            {
                WriteServiceError(result);
                return 4;
            }

            Console.WriteLine($"REVISE id={DisplayText(mutation, "nodeId")} revision={DisplayText(mutation, "workspaceRevision")} contentRevision={DisplayText(mutation, "contentRevision")} bytes={DisplayText(mutation, "length")} sha256={DisplayText(mutation, "sha256")}");
            return 0;
        }
        finally
        {
            if (content is { Length: > 0 })
            {
                CryptographicOperations.ZeroMemory(content);
            }
        }
    }

    private static async Task<int> WorkspaceReadAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--file-id", "--revision", "--output-file");
        var controlPipe = ControlPipe(options);
        var fileId = options.Required("--file-id");
        var outputFile = options.Optional("--output-file");
        long? revision = null;
        if (options.Optional("--revision") is { } revisionText)
        {
            if (!long.TryParse(revisionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed < 0)
            {
                return Usage();
            }

            revision = parsed;
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceFileReadOperation,
                fileId,
                WorkspaceContentRevision: revision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "content") ||
            !result.Reply.TryGetProperty("contentBase64", out var contentValue) ||
            contentValue.ValueKind != JsonValueKind.String)
        {
            WriteServiceError(result);
            return 4;
        }

        var bytes = Convert.FromBase64String(contentValue.GetString() ?? string.Empty);
        var file = TryWorkspaceObject(result.Reply, "workspaceFile", out var fileElement) ? fileElement : default;
        try
        {
            if (outputFile is null)
            {
                var output = Console.OpenStandardOutput();
                await output.WriteAsync(bytes).ConfigureAwait(false);
                await output.FlushAsync().ConfigureAwait(false);
            }
            else
            {
                await using var output = new FileStream(outputFile, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                await output.WriteAsync(bytes).ConfigureAwait(false);
                await output.FlushAsync().ConfigureAwait(false);
                Console.WriteLine($"READ content bytes={bytes.Length} revision={DisplayText(file, "revision")} sha256={DisplayText(file, "sha256")}");
            }

            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    /// <summary>
    /// S13-T1 the foreground document surface. `open <file-id>` binds exactly
    /// one workspace file and content revision to one browser session with a
    /// private, same-origin capability, serves the document through the same
    /// owner service read the CLI uses, and accepts an explicit save only with
    /// the bound content revision. The command stays in the foreground until
    /// Ctrl+C, the optional explicit lifetime, or a shutdown; a vault lock
    /// makes every subsequent read or save fail closed. No document text is
    /// written to a file, a URL or a log, and the browser receives no key,
    /// file handle or general owner operation.
    /// </summary>
    public static async Task<int> RunOpenAsync(string[] args)
    {
        string? controlPipe = null;
        string? fileId = null;
        long? revision = null;
        long? anchorOffset = null;
        long? anchorLength = null;
        string? anchorSha256 = null;
        var noBrowser = false;
        var lifetimeSeconds = (int?)null;
        for (var index = 0; index < args.Length;)
        {
            var argument = args[index];
            if (string.Equals(argument, "--no-browser", StringComparison.Ordinal))
            {
                noBrowser = true;
                index++;
                continue;
            }

            if (!argument.StartsWith("--", StringComparison.Ordinal))
            {
                if (fileId is not null)
                {
                    return OpenUsage();
                }

                fileId = argument;
                index++;
                continue;
            }

            if (index + 1 >= args.Length)
            {
                return OpenUsage();
            }

            var value = args[index + 1];
            switch (argument)
            {
                case "--control-pipe" when controlPipe is null:
                    controlPipe = value;
                    break;
                case "--revision" when long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedRevision) && parsedRevision >= 1:
                    revision = parsedRevision;
                    break;
                case "--lifetime-seconds" when int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedLifetime) && parsedLifetime >= 1:
                    lifetimeSeconds = parsedLifetime;
                    break;
                case "--anchor-offset" when anchorOffset is null &&
                    long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedAnchorOffset) && parsedAnchorOffset >= 0:
                    anchorOffset = parsedAnchorOffset;
                    break;
                case "--anchor-length" when anchorLength is null &&
                    long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedAnchorLength) && parsedAnchorLength > 0:
                    anchorLength = parsedAnchorLength;
                    break;
                case "--anchor-sha256" when anchorSha256 is null && IsSha256(value):
                    anchorSha256 = value;
                    break;
                default:
                    return OpenUsage();
            }

            index += 2;
        }

        if (string.IsNullOrWhiteSpace(controlPipe) || string.IsNullOrWhiteSpace(fileId))
        {
            return OpenUsage();
        }

        var hasAnchor = anchorOffset is not null || anchorLength is not null || anchorSha256 is not null;
        if (hasAnchor && (anchorOffset is null || anchorLength is null || anchorSha256 is null || revision is null))
        {
            return OpenUsage();
        }

        var tree = await InvokeOwnerAsync(
            controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerWorkspaceTreeOperation))
            .ConfigureAwait(false);
        if (!tree.Success || (!HasStatus(tree.Reply, "workspace") && !HasStatus(tree.Reply, "workspace_empty")))
        {
            WriteServiceError(tree);
            return 3;
        }

        string? name = null;
        long? currentRevision = null;
        if (TryWorkspaceObject(tree.Reply, "workspaceTree", out var workspaceTree) &&
            workspaceTree.TryGetProperty("nodes", out var nodes) && nodes.ValueKind == JsonValueKind.Array)
        {
            foreach (var node in nodes.EnumerateArray())
            {
                if (node.TryGetProperty("id", out var idValue) && idValue.ValueKind == JsonValueKind.String &&
                    string.Equals(idValue.GetString(), fileId, StringComparison.Ordinal) &&
                    node.TryGetProperty("kind", out var kindValue) && kindValue.ValueKind == JsonValueKind.String &&
                    string.Equals(kindValue.GetString(), WorkspaceNodeKinds.File, StringComparison.Ordinal) &&
                    node.TryGetProperty("name", out var nameValue) && nameValue.ValueKind == JsonValueKind.String &&
                    node.TryGetProperty("contentRevision", out var revisionValue) && revisionValue.TryGetInt64(out var liveRevision))
                {
                    name = nameValue.GetString();
                    currentRevision = liveRevision;
                    break;
                }
            }
        }

        if (name is null)
        {
            Console.Error.WriteLine("ERROR workspace_not_found: the selected live workspace file is not in the tree.");
            return 3;
        }
        if (hasAnchor && currentRevision != revision)
        {
            Console.Error.WriteLine("ERROR workspace_anchor_stale: the selected search anchor no longer names the current file revision.");
            return 3;
        }

        var gateway = new DocumentBridge.OwnerDocumentGateway(controlPipe);
        var read = await gateway.ReadAsync(fileId, revision ?? 0, null, CancellationToken.None).ConfigureAwait(false);
        if (!read.Success)
        {
            Console.Error.WriteLine("ERROR " + (read.ErrorCode ?? "service_rejected_request") + ": the document revision could not be read.");
            if (read.ErrorCode is not null && OwnerGuidance.TryGetForCode(read.ErrorCode, out var guidance))
            {
                Console.Error.WriteLine("HINT " + guidance);
            }

            return 3;
        }
        try
        {

            var initialTextOffset = 0;
            WorkspaceSearchTextRange? selectedTextRange = null;
            if (hasAnchor)
            {
                var selectedOffset = anchorOffset!.Value;
                var selectedLength = anchorLength!.Value;
                if (read.Revision != revision ||
                    selectedOffset > read.Content.LongLength ||
                    selectedLength > read.Content.LongLength - selectedOffset)
                {
                    Console.Error.WriteLine("ERROR workspace_anchor_invalid: the selected byte range is not present in the pinned revision.");
                    return 3;
                }

                Span<byte> actualDigest = stackalloc byte[32];
                SHA256.HashData(read.Content.AsSpan(checked((int)selectedOffset), checked((int)selectedLength)), actualDigest);
                if (!string.Equals(Convert.ToHexString(actualDigest), anchorSha256, StringComparison.OrdinalIgnoreCase))
                {
                    Console.Error.WriteLine("ERROR workspace_anchor_mismatch: the selected byte range does not match its pinned digest.");
                    return 3;
                }


                var current = await ReadWorkspaceSearchTreeAsync(controlPipe).ConfigureAwait(false);
                if (!current.Success)
                {
                    WriteServiceError(current.Response);
                    return 3;
                }

                var currentNode = current.Snapshot?.Nodes.FirstOrDefault(node =>
                    string.Equals(node.Id, fileId, StringComparison.Ordinal) && node.Kind == WorkspaceNodeKind.File);
                if (currentNode is null)
                {
                    Console.Error.WriteLine("ERROR workspace_not_found: the selected live workspace file is not in the tree.");
                    return 3;
                }

                if (currentNode.ContentRevision != revision)
                {
                    Console.Error.WriteLine("ERROR workspace_anchor_stale: the selected search anchor no longer names the current file revision.");
                    return 3;
                }

                name = currentNode.Name;
            }

            var analysis = DocumentBridge.DocumentSurface.Analyze(name, read.Content);
            if (hasAnchor)
            {
                if (analysis.Text is null ||
                    !WorkspaceSearch.TryMapByteRange(
                        read.Content,
                        analysis.Text,
                        anchorOffset!.Value,
                        anchorLength!.Value,
                        out selectedTextRange) ||
                    selectedTextRange is null)
                {
                    Console.Error.WriteLine("ERROR workspace_anchor_invalid: the selected byte range is not a valid text anchor.");
                    return 3;
                }

                initialTextOffset = WorkspaceSearch.LineStart(analysis.Text, selectedTextRange.Offset);
            }

            var now = DateTimeOffset.UtcNow;
            var expiresUtc = lifetimeSeconds is { } seconds
                ? now.AddSeconds(seconds)
                : (DateTimeOffset?)null;
            using var session = new DocumentBridge.DocumentSession(
                fileId,
                name,
                read.Revision,
                read.Length,
                read.Sha256,
                read.UnlockEpoch,
                analysis.Profile,
                now,
                expiresUtc,
                initialTextOffset,
                selectedTextRange?.Offset,
                selectedTextRange?.Length);
            using var server = DocumentBridge.DocumentBridgeServer.Start(session, gateway);
            using var stop = new CancellationTokenSource();
            var ended = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            ConsoleCancelEventHandler cancel = (_, eventArgs) =>
            {
                eventArgs.Cancel = true;
                if (ended.TrySetResult("closed"))
                {
                    stop.Cancel();
                }
            };
            Console.CancelKeyPress += cancel;
            using var timer = lifetimeSeconds is { } lifetime
                ? new Timer(
                    _ =>
                    {
                        if (ended.TrySetResult("expired"))
                        {
                            stop.Cancel();
                        }
                    },
                    null,
                    TimeSpan.FromSeconds(lifetime),
                    Timeout.InfiniteTimeSpan)
                : null;
            try
            {
                var location = selectedTextRange is null
                    ? string.Empty
                    : $" anchorOffset={anchorOffset!.Value.ToString(CultureInfo.InvariantCulture)} " +
                      $"anchorLength={anchorLength!.Value.ToString(CultureInfo.InvariantCulture)} anchorSha256={anchorSha256} " +
                      $"textOffset={selectedTextRange.Offset.ToString(CultureInfo.InvariantCulture)}";
                Console.WriteLine(
                    $"OPEN document id={fileId} name={JsonSerializer.Serialize(name)} revision={read.Revision} " +
                    $"format={analysis.Profile.FormatLabel} encoding={analysis.Profile.EncodingLabel} " +
                    $"newlines={analysis.Profile.NewlineLabel} state={analysis.Profile.State} " +
                    $"editable={analysis.Profile.Editable.ToString().ToLowerInvariant()}{location} url={server.Url}");
                if (!noBrowser)
                {
                    TryOpenBrowser(server.Url);
                }

                await server.RunAsync(stop.Token).ConfigureAwait(false);
            }
            finally
            {
                Console.CancelKeyPress -= cancel;
            }

            Console.WriteLine("OPEN " + (ended.Task.IsCompleted ? await ended.Task.ConfigureAwait(false) : "closed"));
            return 0;
        }
        finally
        {
            if (read.Content.Length > 0)
            {
                CryptographicOperations.ZeroMemory(read.Content);
            }
        }
    }

    private static int OpenUsage()
    {
        Console.Error.WriteLine("Usage: MetaBrain.Cli.exe open <file-id> --control-pipe <pipe> [--revision <n>] [--anchor-offset <bytes> --anchor-length <bytes> --anchor-sha256 <digest>] [--no-browser] [--lifetime-seconds <n>]");
        Console.Error.WriteLine("An anchored open requires the current revision and matching byte-range digest; the browser starts at that exact selected source location.");
        return 2;
    }
    private static bool IsSha256(string value) =>
        value.Length == 64 && value.All(Uri.IsHexDigit);

    private static void TryOpenBrowser(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
        {
            Console.Error.WriteLine("WARN browser_launch_failed: " + exception.GetType().Name + "; open the printed URL in a browser.");
        }
    }

    /// <summary>
    /// S12-T3 renames one live node without touching its identity, parent,
    /// descendants, retained bytes or anchors. Both the workspace tree
    /// revision and the node's own revision must be the ones the owner saw,
    /// and an occupied sibling name is refused, never overwritten.
    /// </summary>
    private static async Task<int> WorkspaceRenameAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--node-id", "--name", "--expected-tree-revision", "--expected-node-revision");
        var controlPipe = ControlPipe(options);
        var nodeId = options.Required("--node-id");
        var name = options.Required("--name");
        if (!TryParseRevision(options, "--expected-tree-revision", out var treeRevision) ||
            !TryParseRevision(options, "--expected-node-revision", out var nodeRevision) ||
            nodeRevision < 1)
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceNodeRenameOperation,
                nodeId,
                WorkspaceName: name,
                WorkspaceTreeRevision: treeRevision,
                WorkspaceNodeRevision: nodeRevision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_mutated") ||
            !TryWorkspaceObject(result.Reply, "workspaceMutation", out var mutation))
        {
            WriteServiceError(result);
            return 4;
        }

        Console.WriteLine($"RENAME id={DisplayText(mutation, "nodeId")} revision={DisplayText(mutation, "workspaceRevision")} nodeRevision={DisplayText(mutation, "nodeRevision")}");
        return 0;
    }

    /// <summary>
    /// S12-T3 moves one live node to another live folder without touching its
    /// identity, descendant identities, retained bytes or anchors. A cycle, a
    /// non-folder destination and an occupied destination name are refused.
    /// </summary>
    private static async Task<int> WorkspaceMoveAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--node-id", "--parent-id", "--expected-tree-revision", "--expected-node-revision");
        var controlPipe = ControlPipe(options);
        var nodeId = options.Required("--node-id");
        var parentId = options.Required("--parent-id");
        if (!TryParseRevision(options, "--expected-tree-revision", out var treeRevision) ||
            !TryParseRevision(options, "--expected-node-revision", out var nodeRevision) ||
            nodeRevision < 1)
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceNodeMoveOperation,
                nodeId,
                WorkspaceParentId: parentId,
                WorkspaceTreeRevision: treeRevision,
                WorkspaceNodeRevision: nodeRevision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_mutated") ||
            !TryWorkspaceObject(result.Reply, "workspaceMutation", out var mutation))
        {
            WriteServiceError(result);
            return 4;
        }

        Console.WriteLine($"MOVE id={DisplayText(mutation, "nodeId")} revision={DisplayText(mutation, "workspaceRevision")} nodeRevision={DisplayText(mutation, "nodeRevision")}");
        return 0;
    }

    /// <summary>
    /// S12-T3 copies one file or one folder subtree with fresh identities and
    /// independent content revisions. The source keeps its own bytes and
    /// revisions; the copy inherits no anchor or other cross-document
    /// reference.
    /// </summary>
    private static async Task<int> WorkspaceCopyAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--node-id", "--parent-id", "--name", "--expected-tree-revision");
        var controlPipe = ControlPipe(options);
        var nodeId = options.Required("--node-id");
        var parentId = options.Required("--parent-id");
        if (!TryParseRevision(options, "--expected-tree-revision", out var treeRevision))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceNodeCopyOperation,
                nodeId,
                WorkspaceParentId: parentId,
                WorkspaceName: options.Optional("--name"),
                WorkspaceTreeRevision: treeRevision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_copied") ||
            !TryWorkspaceObject(result.Reply, "workspaceCopy", out var copy))
        {
            WriteServiceError(result);
            return 4;
        }

        Console.WriteLine($"COPY id={DisplayText(copy, "nodeId")} parent={DisplayText(copy, "parentId")} name={JsonSerializer.Serialize(GetWorkspaceName(copy))} revision={DisplayText(copy, "workspaceRevision")} folders={DisplayText(copy, "folders")} files={DisplayText(copy, "files")}");
        return 0;
    }

    /// <summary>
    /// S12-T3 prints exactly what a delete would tombstone at the current
    /// revision, with the confirmation token the delete requires. It changes
    /// nothing.
    /// </summary>
    private static async Task<int> WorkspaceDeletePreviewAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--node-id");
        var controlPipe = ControlPipe(options);
        var nodeId = options.Required("--node-id");
        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceNodeDeletePreviewOperation,
                nodeId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_delete_preview") ||
            !TryWorkspaceObject(result.Reply, "workspaceDeletePreview", out var preview))
        {
            WriteServiceError(result);
            return 4;
        }

        if (preview.TryGetProperty("descendants", out var descendants) &&
            descendants.ValueKind == JsonValueKind.Array)
        {
            foreach (var descendant in descendants.EnumerateArray())
            {
                Console.WriteLine($"NODE kind={DisplayText(descendant, "kind")} id={DisplayText(descendant, "nodeId")} parent={DisplayText(descendant, "parentId")} name={JsonSerializer.Serialize(GetWorkspaceName(descendant))} revision={DisplayText(descendant, "revision")}");
            }

            Console.WriteLine($"DELETE PREVIEW kind={DisplayText(preview, "kind")} id={DisplayText(preview, "nodeId")} name={JsonSerializer.Serialize(GetWorkspaceName(preview))} revision={DisplayText(preview, "treeRevision")} nodeRevision={DisplayText(preview, "nodeRevision")} descendants={descendants.GetArrayLength().ToString(CultureInfo.InvariantCulture)} preview={DisplayText(preview, "preview")}");
            return 0;
        }

        WriteServiceError(result);
        return 4;
    }

    /// <summary>
    /// S12-T3 tombstones the node and descendants exactly as previewed. The
    /// confirmation token must match the live state, so a folder delete cannot
    /// outrun its own preview and a stale revision never deletes anything.
    /// </summary>
    private static async Task<int> WorkspaceDeleteAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--node-id", "--expected-tree-revision", "--expected-node-revision", "--preview");
        var controlPipe = ControlPipe(options);
        var nodeId = options.Required("--node-id");
        var preview = options.Required("--preview");
        if (!TryParseRevision(options, "--expected-tree-revision", out var treeRevision) ||
            !TryParseRevision(options, "--expected-node-revision", out var nodeRevision) ||
            nodeRevision < 1)
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceNodeDeleteOperation,
                nodeId,
                WorkspaceTreeRevision: treeRevision,
                WorkspaceNodeRevision: nodeRevision,
                WorkspacePreviewToken: preview)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_deleted") ||
            !TryWorkspaceObject(result.Reply, "workspaceDelete", out var deleted))
        {
            WriteServiceError(result);
            return 4;
        }

        Console.WriteLine($"DELETE id={DisplayText(deleted, "nodeId")} deletion={DisplayText(deleted, "deletionId")} revision={DisplayText(deleted, "workspaceRevision")} folders={DisplayText(deleted, "folders")} files={DisplayText(deleted, "files")}");
        return 0;
    }

    /// <summary>
    /// S12-T3 restores the deletion group one tombstone belongs to, and only
    /// into locations that are still free. It never revives anything that was
    /// not part of that deletion.
    /// </summary>
    private static async Task<int> WorkspaceRestoreAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--node-id", "--expected-tree-revision");
        var controlPipe = ControlPipe(options);
        var nodeId = options.Required("--node-id");
        if (!TryParseRevision(options, "--expected-tree-revision", out var treeRevision))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceNodeRestoreOperation,
                nodeId,
                WorkspaceTreeRevision: treeRevision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_restored") ||
            !TryWorkspaceObject(result.Reply, "workspaceMutation", out var mutation))
        {
            WriteServiceError(result);
            return 4;
        }

        var restored = result.Reply.TryGetProperty("workspaceRestoredNodes", out var restoredValue) &&
            restoredValue.ValueKind == JsonValueKind.Number
            ? restoredValue.GetInt32().ToString(CultureInfo.InvariantCulture)
            : "0";
        Console.WriteLine($"RESTORE id={DisplayText(mutation, "nodeId")} revision={DisplayText(mutation, "workspaceRevision")} nodeRevision={DisplayText(mutation, "nodeRevision")} restored={restored}");
        return 0;
    }

    private static async Task<int> WorkspaceTombstonesAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(
            ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceTombstonesOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_tombstones") ||
            !result.Reply.TryGetProperty("workspaceTombstones", out var tombstones) ||
            tombstones.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 4;
        }

        foreach (var tombstone in tombstones.EnumerateArray())
        {
            Console.WriteLine($"TOMBSTONE kind={DisplayText(tombstone, "kind")} id={DisplayText(tombstone, "nodeId")} parent={DisplayText(tombstone, "parentId")} name={JsonSerializer.Serialize(GetWorkspaceName(tombstone))} deletion={DisplayText(tombstone, "deletionId")} revision={DisplayText(tombstone, "revision")} contentRevision={DisplayText(tombstone, "contentRevision")}");
        }

        Console.WriteLine($"TOMBSTONES count={tombstones.GetArrayLength().ToString(CultureInfo.InvariantCulture)}");
        return 0;
    }

    /// <summary>
    /// S12-T3 pins a citation anchor to a byte range of the file's current
    /// content revision. The anchor stores the document id, that exact revision
    /// and the digest of the anchored bytes, never a path or display name.
    /// </summary>
    private static async Task<int> WorkspaceAnchorCreateAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--file-id", "--expected-content-revision", "--offset", "--length", "--expected-tree-revision");
        var controlPipe = ControlPipe(options);
        var fileId = options.Required("--file-id");
        if (!TryParseRevision(options, "--expected-content-revision", out var contentRevision) ||
            contentRevision < 1 ||
            !TryParseRevision(options, "--expected-tree-revision", out var treeRevision) ||
            !long.TryParse(options.Required("--offset"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var offset) ||
            offset < 0 ||
            !long.TryParse(options.Required("--length"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var length) ||
            length < 1)
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceAnchorCreateOperation,
                fileId,
                WorkspaceContentRevision: contentRevision,
                WorkspaceAnchorOffset: offset,
                WorkspaceAnchorLength: length,
                WorkspaceTreeRevision: treeRevision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_anchor") ||
            !TryWorkspaceObject(result.Reply, "workspaceAnchor", out var anchor))
        {
            WriteServiceError(result);
            return 4;
        }

        WriteWorkspaceAnchor(anchor);
        return 0;
    }

    private static async Task<int> WorkspaceAnchorListAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--file-id");
        var controlPipe = ControlPipe(options);
        var fileId = options.Required("--file-id");
        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceAnchorListOperation,
                fileId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_anchors") ||
            !result.Reply.TryGetProperty("workspaceAnchors", out var anchors) ||
            anchors.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 4;
        }

        foreach (var anchor in anchors.EnumerateArray())
        {
            WriteWorkspaceAnchor(anchor);
        }

        Console.WriteLine($"ANCHORS file={fileId} count={anchors.GetArrayLength().ToString(CultureInfo.InvariantCulture)}");
        return 0;
    }

    private static void WriteWorkspaceAnchor(JsonElement anchor) =>
        Console.WriteLine($"ANCHOR id={DisplayText(anchor, "anchorId")} file={DisplayText(anchor, "fileId")} contentRevision={DisplayText(anchor, "contentRevision")} offset={DisplayText(anchor, "offset")} length={DisplayText(anchor, "length")} sha256={DisplayText(anchor, "sha256")} state={DisplayText(anchor, "state")}");

    private static async Task<int> CognitiveAnnotationCreateAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--file-id", "--input-file");
        var controlPipe = ControlPipe(options);
        var fileId = options.Required("--file-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(fileId))
        {
            return Usage();
        }

        var draft = await ReadCognitiveAnnotationInputAsync(options.Required("--input-file")).ConfigureAwait(false);
        if (draft is null)
        {
            Console.Error.WriteLine("ERROR cognitive_annotation_input_unreadable");
            return 4;
        }

        try
        {
            if (draft.Length is <= 0 or > CognitiveAnnotationCodec.MaximumPayloadBytes)
            {
                Console.Error.WriteLine("ERROR cognitive_annotation_input_size");
                return 4;
            }

            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(
                    ServiceRequestHandler.CurrentProtocolVersion,
                    ServiceRequestHandler.OwnerCognitiveAnnotationCreateOperation,
                    ResourceId: fileId,
                    ContentBase64: Convert.ToBase64String(draft))).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "cognitive_annotation_created") ||
                !TryCognitiveAnnotationObject(result.Reply, out var annotation))
            {
                WriteServiceError(result);
                return 4;
            }

            WriteCognitiveAnnotation(annotation);
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(draft);
        }
    }

    private static async Task<int> CognitiveAnnotationListAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerCognitiveAnnotationListOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "cognitive_annotations") ||
            !result.Reply.TryGetProperty("cognitiveAnnotations", out var annotations) ||
            annotations.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 4;
        }

        foreach (var annotation in annotations.EnumerateArray())
        {
            Console.WriteLine(
                $"ANNOTATION id={DisplayText(annotation, "id")} revision={DisplayText(annotation, "revision")} " +
                $"zone={DisplayText(annotation, "zoneId")}");
        }

        Console.WriteLine($"ANNOTATIONS count={annotations.GetArrayLength().ToString(CultureInfo.InvariantCulture)}");
        return 0;
    }

    private static async Task<int> CognitiveAnnotationQueryAsync(CommandOptions options)
    {
        options.RequireOnly(
            "--control-pipe",
            "--facet",
            "--kind",
            "--review-status",
            "--origin",
            "--source-availability");

        CognitiveFacet? facet = null;
        if (options.Optional("--facet") is { } facetText)
        {
            if (!TryParseCognitiveFilter(facetText, out CognitiveFacet parsed))
            {
                return Usage();
            }

            facet = parsed;
        }

        MemoryKind? kind = null;
        if (options.Optional("--kind") is { } kindText)
        {
            if (!TryParseCognitiveFilter(kindText, out MemoryKind parsed))
            {
                return Usage();
            }

            kind = parsed;
        }

        CognitiveAnnotationReviewStatus? reviewStatus = null;
        if (options.Optional("--review-status") is { } reviewText)
        {
            if (!TryParseCognitiveFilter(reviewText, out CognitiveAnnotationReviewStatus parsed))
            {
                return Usage();
            }

            reviewStatus = parsed;
        }

        CognitiveAnnotationOrigin? origin = null;
        if (options.Optional("--origin") is { } originText)
        {
            if (!TryParseCognitiveFilter(originText, out CognitiveAnnotationOrigin parsed))
            {
                return Usage();
            }

            origin = parsed;
        }

        SourceAvailability? sourceAvailability = null;
        if (options.Optional("--source-availability") is { } availabilityText)
        {
            if (!TryParseCognitiveFilter(availabilityText, out SourceAvailability parsed))
            {
                return Usage();
            }

            sourceAvailability = parsed;
        }

        var filter = new CognitiveAnnotationFilter(facet, kind, reviewStatus, origin, sourceAvailability);
        var rows = await QueryCognitiveAnnotationRowsAsync(ControlPipe(options), filter).ConfigureAwait(false);
        if (rows is null)
        {
            return 4;
        }

        Console.WriteLine(
            $"ANNOTATION QUERY count={rows.Count.ToString(CultureInfo.InvariantCulture)} " +
            $"facet={filter.Facet?.ToString() ?? "any"} kind={filter.Kind?.ToString() ?? "any"} " +
            $"reviewStatus={filter.ReviewStatus?.ToString() ?? "any"} origin={filter.Origin?.ToString() ?? "any"} " +
            $"sourceAvailability={filter.SourceAvailability?.ToString() ?? "any"}");
        foreach (var row in rows)
        {
            Console.WriteLine(row);
        }

        if (rows.Count == 0)
        {
            Console.WriteLine("ANNOTATION QUERY no_match");
        }

        return 0;
    }


    private static async Task<int> CognitiveAnnotationReadAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--resource-revision");
        var resourceId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId))
        {
            return Usage();
        }

        long? revision = null;
        if (options.Optional("--resource-revision") is { } revisionText)
        {
            if (!long.TryParse(revisionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed < 1)
            {
                return Usage();
            }

            revision = parsed;
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerCognitiveAnnotationReadOperation,
                ResourceId: resourceId,
                ResourceRevision: revision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "cognitive_annotation") ||
            !TryCognitiveAnnotationObject(result.Reply, out var annotation))
        {
            WriteServiceError(result);
            return 4;
        }

        WriteCognitiveAnnotation(annotation);
        return 0;
    }

    private static async Task<int> CognitiveAnnotationCorrectAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--expected-revision", "--input-file");
        var resourceId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId) ||
            !long.TryParse(options.Required("--expected-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var expectedRevision) ||
            expectedRevision < 1)
        {
            return Usage();
        }

        var correction = await ReadCognitiveAnnotationInputAsync(options.Required("--input-file")).ConfigureAwait(false);
        if (correction is null)
        {
            Console.Error.WriteLine("ERROR cognitive_annotation_input_unreadable");
            return 4;
        }

        try
        {
            if (correction.Length is <= 0 or > CognitiveAnnotationCodec.MaximumPayloadBytes)
            {
                Console.Error.WriteLine("ERROR cognitive_annotation_input_size");
                return 4;
            }

            var result = await InvokeOwnerAsync(ControlPipe(options),
                new ServiceRequest(
                    ServiceRequestHandler.CurrentProtocolVersion,
                    ServiceRequestHandler.OwnerCognitiveAnnotationCorrectOperation,
                    ResourceId: resourceId,
                    ContentBase64: Convert.ToBase64String(correction),
                    ResourceRevision: expectedRevision)).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "cognitive_annotation_corrected") ||
                !TryCognitiveAnnotationObject(result.Reply, out var annotation))
            {
                WriteServiceError(result);
                return 4;
            }

            WriteCognitiveAnnotation(annotation);
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(correction);
        }
    }

    private static async Task<int> CognitiveAnnotationReviewAsync(CommandOptions options, bool accept)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--expected-revision", "--reason");
        var resourceId = options.Required("--resource-id");
        var reason = options.Optional("--reason");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId) ||
            !long.TryParse(options.Required("--expected-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var expectedRevision) ||
            expectedRevision < 1 ||
            (!accept && string.IsNullOrWhiteSpace(reason)))
        {
            return Usage();
        }

        byte[]? review = reason is null
            ? null
            : JsonSerializer.SerializeToUtf8Bytes(new { reason }, JsonOptions);
        try
        {
            var result = await InvokeOwnerAsync(ControlPipe(options),
                new ServiceRequest(
                    ServiceRequestHandler.CurrentProtocolVersion,
                    accept
                        ? ServiceRequestHandler.OwnerCognitiveAnnotationAcceptOperation
                        : ServiceRequestHandler.OwnerCognitiveAnnotationRejectOperation,
                    ResourceId: resourceId,
                    ContentBase64: review is null ? null : Convert.ToBase64String(review),
                    ResourceRevision: expectedRevision)).ConfigureAwait(false);
            var status = accept ? "cognitive_annotation_accepted" : "cognitive_annotation_rejected";
            if (!result.Success || !HasStatus(result.Reply, status) ||
                !TryCognitiveAnnotationObject(result.Reply, out var annotation))
            {
                WriteServiceError(result);
                return 4;
            }

            WriteCognitiveAnnotation(annotation);
            return 0;
        }
        finally
        {
            if (review is { Length: > 0 })
            {
                CryptographicOperations.ZeroMemory(review);
            }
        }
    }

    private static async Task<byte[]?> ReadCognitiveAnnotationInputAsync(string inputPath)
    {
        try
        {
            return await File.ReadAllBytesAsync(inputPath).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool TryCognitiveAnnotationObject(JsonElement reply, out JsonElement annotation)
    {
        if (reply.ValueKind == JsonValueKind.Object &&
            reply.TryGetProperty("cognitiveAnnotation", out annotation) &&
            annotation.ValueKind == JsonValueKind.Object)
        {
            return true;
        }

        annotation = default;
        return false;
    }

    private static void WriteCognitiveAnnotation(JsonElement annotation)
    {
        Console.WriteLine(
            $"ANNOTATION id={DisplayText(annotation, "id")} revision={DisplayText(annotation, "revision")} " +
            $"schema={DisplayText(annotation, "schemaVersion")} origin={DisplayText(annotation, "origin")} " +
            $"review={DisplayText(annotation, "reviewStatus")} kind={DisplayText(annotation, "kind")} " +
            $"author={DisplayText(annotation, "author")} executor={DisplayText(annotation, "executor")} " +
            $"method={DisplayText(annotation, "creationMethod")} evidence={DisplayText(annotation, "evidence")} " +
            $"level={DisplayText(annotation, "level")}");
        Console.WriteLine("FACETS " + CognitiveAnnotationFacetList(annotation, "facets"));

        if (annotation.TryGetProperty("anchor", out var anchor) && anchor.ValueKind == JsonValueKind.Object)
        {
            Console.WriteLine(
                $"ANCHOR id={DisplayText(anchor, "anchorId")} file={DisplayText(anchor, "fileId")} " +
                $"contentRevision={DisplayText(anchor, "contentRevision")} offset={DisplayText(anchor, "offset")} " +
                $"length={DisplayText(anchor, "length")} sha256={DisplayText(anchor, "sha256")} " +
                $"state={DisplayText(anchor, "state")} availability={DisplayText(annotation, "sourceAvailability")}");
        }

        if (annotation.TryGetProperty("history", out var history) && history.ValueKind == JsonValueKind.Array)
        {
            foreach (var version in history.EnumerateArray())
            {
                Console.WriteLine(
                    $"HISTORY revision={DisplayText(version, "revision")} action={DisplayText(version, "action")} " +
                    $"previousReview={DisplayText(version, "previousReviewStatus")} " +
                    $"review={DisplayText(version, "reviewStatus")} origin={DisplayText(version, "origin")} " +
                    $"facets={CognitiveAnnotationFacetList(version, "facets")} kind={DisplayText(version, "kind")} " +
                    $"author={DisplayText(version, "author")} executor={DisplayText(version, "executor")} " +
                    $"method={DisplayText(version, "creationMethod")} evidence={DisplayText(version, "evidence")} " +
                    $"level={DisplayText(version, "level")} actor={DisplayText(version, "actor")} " +
                    $"recordedAtUtc={DisplayText(version, "recordedAtUtc")} reason={JsonSerializer.Serialize(JsonValueText(version, "reason"))}");
            }
        }
    }

    private static string CognitiveAnnotationFacetList(JsonElement annotation, string property)
    {
        if (!annotation.TryGetProperty(property, out var facets) || facets.ValueKind != JsonValueKind.Array)
        {
            return "unknown";
        }

        var values = facets.EnumerateArray()
            .Where(facet => facet.ValueKind == JsonValueKind.String)
            .Select(facet => facet.GetString() ?? "unknown")
            .ToArray();
        return values.Length == 0 ? "none" : string.Join(",", values);
    }

    private sealed record CognitiveAnnotationFilter(
        CognitiveFacet? Facet,
        MemoryKind? Kind,
        CognitiveAnnotationReviewStatus? ReviewStatus,
        CognitiveAnnotationOrigin? Origin,
        SourceAvailability? SourceAvailability);

    private static async Task<List<string>?> QueryCognitiveAnnotationRowsAsync(
        string controlPipe,
        CognitiveAnnotationFilter filter,
        string rowPrefix = "ANNOTATION")
    {
        var listing = await InvokeOwnerAsync(
            controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerCognitiveAnnotationListOperation)).ConfigureAwait(false);
        if (!listing.Success || !HasStatus(listing.Reply, "cognitive_annotations") ||
            !listing.Reply.TryGetProperty("cognitiveAnnotations", out var annotations) ||
            annotations.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(listing);
            return null;
        }

        var rows = new List<string>();
        foreach (var identity in annotations.EnumerateArray())
        {
            if (identity.ValueKind != JsonValueKind.Object)
            {
                Console.Error.WriteLine("ERROR cognitive_annotation_list_invalid");
                return null;
            }

            var annotationId = JsonValueText(identity, "id");
            if (!long.TryParse(JsonValueText(identity, "revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var revision) ||
                revision < 1 ||
                !ServiceSettingsLoader.IsSafeIdentifier(annotationId))
            {
                Console.Error.WriteLine("ERROR cognitive_annotation_list_invalid");
                return null;
            }

            var read = await InvokeOwnerAsync(
                controlPipe,
                new ServiceRequest(
                    ServiceRequestHandler.CurrentProtocolVersion,
                    ServiceRequestHandler.OwnerCognitiveAnnotationReadOperation,
                    ResourceId: annotationId,
                    ResourceRevision: revision)).ConfigureAwait(false);
            if (!read.Success || !HasStatus(read.Reply, "cognitive_annotation") ||
                !TryCognitiveAnnotationObject(read.Reply, out var annotation))
            {
                WriteServiceError(read);
                return null;
            }

            if (CognitiveAnnotationMatches(annotation, filter))
            {
                rows.Add(FormatCognitiveAnnotationQueryRow(annotation, rowPrefix));
            }
        }

        return rows;
    }

    private static bool CognitiveAnnotationMatches(JsonElement annotation, CognitiveAnnotationFilter filter)
    {
        if (filter.Facet is { } facet)
        {
            if (!annotation.TryGetProperty("facets", out var facets) || facets.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var foundFacet = false;
            foreach (var value in facets.EnumerateArray())
            {
                if (value.ValueKind == JsonValueKind.String &&
                    TryParseCognitiveFilter(value.GetString() ?? string.Empty, out CognitiveFacet actual) &&
                    actual == facet)
                {
                    foundFacet = true;
                    break;
                }
            }

            if (!foundFacet)
            {
                return false;
            }
        }

        return (filter.Kind is null ||
                (TryParseCognitiveFilter(JsonValueText(annotation, "kind"), out MemoryKind kind) && kind == filter.Kind)) &&
            (filter.ReviewStatus is null ||
                (TryParseCognitiveFilter(JsonValueText(annotation, "reviewStatus"), out CognitiveAnnotationReviewStatus review) &&
                 review == filter.ReviewStatus)) &&
            (filter.Origin is null ||
                (TryParseCognitiveFilter(JsonValueText(annotation, "origin"), out CognitiveAnnotationOrigin origin) &&
                 origin == filter.Origin)) &&
            (filter.SourceAvailability is null ||
                (TryParseCognitiveFilter(JsonValueText(annotation, "sourceAvailability"), out SourceAvailability availability) &&
                 availability == filter.SourceAvailability));
    }

    private static bool TryParseCognitiveFilter<TEnum>(string value, out TEnum parsed)
        where TEnum : struct, Enum
    {
        if (typeof(TEnum) == typeof(CognitiveFacet) &&
            (string.Equals(value, "action-effect", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(value, "action–effect", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(value, "action—effect", StringComparison.OrdinalIgnoreCase)))
        {
            parsed = (TEnum)(object)CognitiveFacet.ActionEffect;
            return true;
        }

        if (typeof(TEnum) == typeof(CognitiveAnnotationOrigin) &&
            string.Equals(value, "ai-suggestion", StringComparison.OrdinalIgnoreCase))
        {
            parsed = (TEnum)(object)CognitiveAnnotationOrigin.AiSuggestion;
            return true;
        }

        if (value.Length == 0)
        {
            parsed = default;
            return false;
        }

        foreach (var character in value)
        {
            if (!char.IsAsciiLetter(character))
            {
                parsed = default;
                return false;
            }
        }

        if (!Enum.TryParse(value, ignoreCase: true, out parsed))
        {
            parsed = default;
            return false;
        }

        return Enum.IsDefined(parsed);
    }

    private static string FormatCognitiveAnnotationQueryRow(JsonElement annotation, string prefix)
    {
        var anchor = annotation.TryGetProperty("anchor", out var anchorValue) && anchorValue.ValueKind == JsonValueKind.Object
            ? anchorValue
            : default;
        return
            $"{prefix} id={DisplayText(annotation, "id")} revision={DisplayText(annotation, "revision")} " +
            $"zone={DisplayText(annotation, "zoneId")} facets=[{CognitiveAnnotationFacetList(annotation, "facets")}] " +
            $"kind={DisplayText(annotation, "kind")} origin={DisplayText(annotation, "origin")} " +
            $"review={DisplayText(annotation, "reviewStatus")} author={DisplayText(annotation, "author")} " +
            $"executor={DisplayText(annotation, "executor")} method={DisplayText(annotation, "creationMethod")} " +
            $"evidence={DisplayText(annotation, "evidence")} level={DisplayText(annotation, "level")} " +
            $"anchor={DisplayText(anchor, "anchorId")} file={DisplayText(anchor, "fileId")} " +
            $"contentRevision={DisplayText(anchor, "contentRevision")} offset={DisplayText(anchor, "offset")} " +
            $"length={DisplayText(anchor, "length")} sha256={DisplayText(anchor, "sha256")} " +
            $"state={DisplayText(anchor, "state")} availability={DisplayText(annotation, "sourceAvailability")}";
    }




    /// <summary>
    /// S12-T4 prints exactly what a plaintext export of the selected file or
    /// folder would disclose: every file at the retained revision the export
    /// would pin, every folder, the in-scope anchors, the new destination
    /// directory, the versioned metadata document and the token the export
    /// requires. It writes nothing.
    /// </summary>
    private static async Task<int> WorkspaceExportPreviewAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--node-id", "--content-revision", "--destination");
        var controlPipe = ControlPipe(options);
        var nodeId = options.Required("--node-id");
        var destination = options.Required("--destination");
        long? contentRevision = null;
        if (options.Optional("--content-revision") is { } revisionText)
        {
            if (!long.TryParse(revisionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed <= 0)
            {
                return Usage();
            }

            contentRevision = parsed;
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceExportPreviewOperation,
                nodeId,
                WorkspaceContentRevision: contentRevision,
                WorkspaceExportDestination: destination)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_export_preview") ||
            !TryWorkspaceObject(result.Reply, "workspaceExportPreview", out var preview))
        {
            WriteServiceError(result);
            return 4;
        }

        var folderCount = WriteExportFolders(preview);
        var fileCount = WriteExportFiles(preview);
        var anchorCount = WriteExportAnchors(preview);
        Console.WriteLine(
            $"EXPORT PREVIEW id={DisplayText(preview, "nodeId")} kind={DisplayText(preview, "kind")} " +
            $"name={JsonSerializer.Serialize(GetWorkspaceName(preview))} revision={DisplayText(preview, "treeRevision")} " +
            $"nodeRevision={DisplayText(preview, "nodeRevision")} contentRevision={DisplayText(preview, "contentRevision")} " +
            $"files={fileCount.ToString(CultureInfo.InvariantCulture)} folders={folderCount.ToString(CultureInfo.InvariantCulture)} " +
            $"anchors={anchorCount.ToString(CultureInfo.InvariantCulture)} tombstonesExcluded={JsonNumberText(preview, "excludedTombstones")} " +
            $"bytes={JsonNumberText(preview, "totalBytes")} destination={JsonSerializer.Serialize(DisplayText(preview, "destination"))} " +
            $"sidecar={JsonSerializer.Serialize(DisplayText(preview, "sidecarPath"))} token={DisplayText(preview, "token")}");
        Console.WriteLine(
            "EXPORT DISCLOSURE every listed file leaves the vault as plaintext original bytes at the destination above; " +
            "lock, delete or purge does not revoke that copy. The vault and every original stay unchanged. " +
            "Repeat with --preview <token> --confirm EXPORT to write exactly this scope.");
        return 0;
    }

    /// <summary>
    /// S12-T4 writes the exact scope the owner previewed as plaintext original
    /// bytes outside the vault. The typed EXPORT confirmation is required here
    /// before the request leaves the client, and the service refuses unless the
    /// preview token still matches the live workspace, revision, scope and
    /// destination.
    /// </summary>
    private static async Task<int> WorkspaceExportAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--node-id", "--content-revision", "--destination", "--preview", "--confirm");
        var controlPipe = ControlPipe(options);
        var nodeId = options.Required("--node-id");
        var destination = options.Required("--destination");
        var previewToken = options.Required("--preview");
        var confirmation = options.Required("--confirm");
        if (!string.Equals(confirmation, "EXPORT", StringComparison.Ordinal))
        {
            Console.Error.WriteLine(
                "ERROR " + WorkspaceErrorCodes.ExportConfirmation +
                ": a plaintext export needs the typed EXPORT confirmation and the preview token; nothing was written.");
            return 4;
        }

        long? contentRevision = null;
        if (options.Optional("--content-revision") is { } revisionText)
        {
            if (!long.TryParse(revisionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed <= 0)
            {
                return Usage();
            }

            contentRevision = parsed;
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceExportOperation,
                nodeId,
                WorkspaceContentRevision: contentRevision,
                WorkspaceExportDestination: destination,
                WorkspaceExportToken: previewToken,
                WorkspaceExportConfirmation: confirmation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_exported") ||
            !TryWorkspaceObject(result.Reply, "workspaceExport", out var export))
        {
            WriteServiceError(result);
            return 4;
        }

        Console.WriteLine(
            $"EXPORT written destination={JsonSerializer.Serialize(DisplayText(export, "destination"))} " +
            $"files={JsonNumberText(export, "files")} folders={JsonNumberText(export, "folders")} " +
            $"bytes={JsonNumberText(export, "totalBytes")} sidecar={JsonSerializer.Serialize(DisplayText(export, "sidecarPath"))} " +
            $"sidecarSha256={DisplayText(export, "sidecarSha256")} revision={DisplayText(export, "treeRevision")}");
        return 0;
    }

    /// <summary>
    /// S18-T2 owner-only, write-free migration preview. It lists every legacy
    /// candidate with its exact digest/length/zone and eligibility, discloses
    /// zone-independent destination semantics and the required verified
    /// pre-migration backup, and returns the token an execute binds to.
    /// </summary>
    private static async Task<int> MigrationPreviewAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerMigrationPreviewOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "migration_preview") ||
            !TryWorkspaceObject(result.Reply, "migrationPreview", out var preview))
        {
            WriteServiceError(result);
            return 4;
        }

        if (preview.TryGetProperty("candidates", out var candidates) && candidates.ValueKind == JsonValueKind.Array)
        {
            foreach (var candidate in candidates.EnumerateArray())
            {
                Console.WriteLine(
                    $"MIGRATION CANDIDATE legacy={DisplayText(candidate, "legacyId")} family={DisplayText(candidate, "family")} " +
                    $"revision={DisplayText(candidate, "revision")} bytes={DisplayText(candidate, "length")} " +
                    $"sha256={DisplayText(candidate, "sha256")} zone={JsonSerializer.Serialize(DisplayText(candidate, "zoneId"))} " +
                    $"destination={JsonSerializer.Serialize(DisplayText(candidate, "destinationPath"))} " +
                    $"eligible={DisplayText(candidate, "eligible")} reason={DisplayText(candidate, "reason")}");
            }
        }

        Console.WriteLine(
            $"MIGRATION PREVIEW vault={DisplayText(preview, "vaultId")} " +
            $"manifestRevision={DisplayText(preview, "manifestRevision")} treeRevision={DisplayText(preview, "treeRevision")} " +
            $"eligible={JsonNumberText(preview, "eligibleCount")} ineligible={JsonNumberText(preview, "ineligibleCount")} " +
            $"token={DisplayText(preview, "token")}");
        Console.WriteLine(
            "MIGRATION DISCLOSURE zone is provenance on the destination, not enforcement: workspace reads/shares authorize by " +
            "file id and revision only. Zoned, oversized and structured-only records stay legacy and are listed above; " +
            "declassification is never offered, bundled or inferred here. No catalog entry, grant, collection, token or session " +
            "is transferred or widened, and the encrypted legacy-id reverse map is the traceability source. This preview " +
            "wrote nothing; repeat with --preview <token> --backup-file <verified-encrypted-backup> --confirm MIGRATE to transfer exactly this eligible set.");
        return 0;
    }

    /// <summary>
    /// S18-T2 guarded ownership transfer. The typed MIGRATE confirmation, the
    /// fresh preview token and a verified consistent encrypted pre-migration
    /// backup are all required before the first write; the service re-derives
    /// the preview and refuses any stale state.
    /// </summary>
    private static async Task<int> MigrationExecuteAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--preview", "--backup-file", "--confirm");
        var controlPipe = ControlPipe(options);
        var previewToken = options.Required("--preview");
        var backupFile = options.Required("--backup-file");
        var confirmation = options.Required("--confirm");
        if (!string.Equals(confirmation, "MIGRATE", StringComparison.Ordinal))
        {
            Console.Error.WriteLine(
                "ERROR migration_confirmation_required: transfer needs the fresh preview token, a verified encrypted " +
                "pre-migration backup and the typed MIGRATE confirmation; nothing was transferred.");
            return 4;
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerMigrationExecuteOperation,
                MigrationToken: previewToken,
                MigrationBackupPath: backupFile,
                MigrationConfirmation: confirmation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "migration_executed") ||
            !TryWorkspaceObject(result.Reply, "migrationExecution", out var execution))
        {
            WriteServiceError(result);
            return 4;
        }

        Console.WriteLine(
            $"MIGRATION EXECUTED vault={DisplayText(execution, "vaultId")} token={DisplayText(execution, "token")} " +
            $"migrated={execution.GetProperty("migrated").GetArrayLength().ToString(CultureInfo.InvariantCulture)} " +
            $"unmigrated={execution.GetProperty("unmigrated").GetArrayLength().ToString(CultureInfo.InvariantCulture)} " +
            $"map={JsonSerializer.Serialize(DisplayText(execution, "mapResourceId"))} " +
            $"mapRevision={DisplayText(execution, "mapRevision")}");
        return 0;
    }

    /// <summary>Read-only owner view of the encrypted legacy-id reverse map.</summary>
    private static async Task<int> MigrationReportAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerMigrationReportOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "migration_report") ||
            !TryWorkspaceObject(result.Reply, "migrationReport", out var report))
        {
            WriteServiceError(result);
            return 4;
        }

        if (report.TryGetProperty("entries", out var entries) && entries.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in entries.EnumerateArray())
            {
                Console.WriteLine(
                    $"MIGRATED legacy={DisplayText(entry, "legacyId")} family={DisplayText(entry, "family")} " +
                    $"legacyRevision={DisplayText(entry, "legacyRevision")} node={DisplayText(entry, "nodeId")} " +
                    $"contentRevision={DisplayText(entry, "contentRevision")} bytes={DisplayText(entry, "length")} " +
                    $"sha256={DisplayText(entry, "sha256")} zone={JsonSerializer.Serialize(DisplayText(entry, "zoneId"))}");
            }
        }

        Console.WriteLine(
            $"MIGRATION REPORT vault={DisplayText(report, "vaultId")} mapRevision={DisplayText(report, "mapRevision")}");
        return 0;
    }

    /// <summary>
    /// S18-T3 owner-only crash-safe resume. A fresh preview token and the
    /// typed RESUME confirmation are required; the service reconciles every
    /// persisted transfer boundary, adopts only exact-byte destinations and
    /// refuses an unrelated occupied destination without writing.
    /// </summary>
    private static async Task<int> MigrationResumeAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--preview", "--confirm");
        var controlPipe = ControlPipe(options);
        var previewToken = options.Required("--preview");
        var confirmation = options.Required("--confirm");
        if (!string.Equals(confirmation, "RESUME", StringComparison.Ordinal))
        {
            Console.Error.WriteLine(
                "ERROR migration_confirmation_required: resume needs the fresh preview token and the typed RESUME confirmation; nothing was resumed.");
            return 4;
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerMigrationResumeOperation,
                MigrationToken: previewToken,
                MigrationConfirmation: confirmation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "migration_resumed") ||
            !TryWorkspaceObject(result.Reply, "migrationResume", out var resumed))
        {
            WriteServiceError(result);
            return 4;
        }

        Console.WriteLine(
            $"MIGRATION RESUMED vault={DisplayText(resumed, "vaultId")} token={DisplayText(resumed, "token")} " +
            $"adopted={resumed.GetProperty("adopted").GetArrayLength().ToString(CultureInfo.InvariantCulture)} " +
            $"created={resumed.GetProperty("created").GetArrayLength().ToString(CultureInfo.InvariantCulture)} " +
            $"verified={resumed.GetProperty("verified").GetArrayLength().ToString(CultureInfo.InvariantCulture)} " +
            $"unmigrated={resumed.GetProperty("unmigrated").GetArrayLength().ToString(CultureInfo.InvariantCulture)} " +
            $"map={JsonSerializer.Serialize(DisplayText(resumed, "mapResourceId"))} " +
            $"mapRevision={DisplayText(resumed, "mapRevision")}");
        Console.WriteLine(
            "MIGRATION RESUME DISCLOSURE an exact-byte destination left by an interrupted transfer is bound to the encrypted reverse map; a destination with different bytes is refused and left untouched. A complete migration is only re-verified and writes nothing. No grant, catalog entry, token or session is transferred. Rollback is the separate whole-vault restore of a verified encrypted backup to a new directory; post-backup writes and exports are excluded, there is no per-record undo or in-place downgrade, and older binaries are not promised to read a post-1.8 vault.");
        return 0;
    }

    /// <summary>
    /// S18-T4 write-free cross-representation purge preview. Names the closed
    /// owner-controlled set and discloses retention/backups and copies outside
    /// control; mints no authority and writes nothing.
    /// </summary>
    private static async Task<int> MigrationPurgePreviewAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--legacy-id");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerMigrationPurgePreviewOperation,
                MigrationLegacyId: options.Required("--legacy-id"))).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "migration_purge_preview") ||
            !TryWorkspaceObject(result.Reply, "migrationPurgePreview", out var preview))
        {
            WriteServiceError(result);
            return 4;
        }

        if (preview.TryGetProperty("ownerControlled", out var impacts) &&
            impacts.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in impacts.EnumerateArray())
            {
                Console.WriteLine(
                    $"PURGE IMPACT category={DisplayText(item, "category")} " +
                    $"id={JsonSerializer.Serialize(DisplayText(item, "resourceId"))} " +
                    $"revision={DisplayText(item, "revision")} detail={JsonSerializer.Serialize(DisplayText(item, "detail"))}");
            }
        }

        foreach (var property in new[] { "retainedBackups", "outsideControl" })
        {
            if (preview.TryGetProperty(property, out var notes) && notes.ValueKind == JsonValueKind.Array)
            {
                foreach (var note in notes.EnumerateArray())
                {
                    Console.WriteLine($"PURGE DISCLOSURE {property}={note.GetString()}");
                }
            }
        }

        Console.WriteLine(
            $"MIGRATION PURGE PREVIEW legacy={DisplayText(preview, "legacyId")} " +
            $"legacyRevision={DisplayText(preview, "legacyRevision")} " +
            $"node={DisplayText(preview, "nodeId")} contentRevision={DisplayText(preview, "contentRevision")} " +
            $"treeRevision={DisplayText(preview, "treeRevision")} mapRevision={DisplayText(preview, "mapRevision")} " +
            $"impact={preview.GetProperty("ownerControlled").GetArrayLength().ToString(CultureInfo.InvariantCulture)} " +
            $"token={DisplayText(preview, "token")}");
        return 0;
    }

    /// <summary>
    /// S18-T4 confirms one fresh cross-representation purge. The typed PURGE
    /// confirmation, the exact previewed impact and the owner reason are all
    /// required; the canonical ledger, workspace node and reverse map are
    /// reconciled in one owner act.
    /// </summary>
    private static async Task<int> MigrationPurgeAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--legacy-id", "--confirm", "--reason");
        var confirmation = options.Required("--confirm");
        if (!string.Equals(confirmation, "PURGE", StringComparison.Ordinal))
        {
            Console.Error.WriteLine(
                "ERROR purge_confirmation_required: a migration purge needs the typed PURGE confirmation and the owner's reason; nothing was purged.");
            return 4;
        }

        var controlPipe = ControlPipe(options);
        var legacyId = options.Required("--legacy-id");
        var previewResult = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerMigrationPurgePreviewOperation,
                MigrationLegacyId: legacyId)).ConfigureAwait(false);
        if (!previewResult.Success ||
            !TryWorkspaceObject(previewResult.Reply, "migrationPurgePreview", out var previewElement))
        {
            WriteServiceError(previewResult);
            return 4;
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerMigrationPurgeOperation,
                MigrationLegacyId: legacyId,
                MigrationConfirmation: confirmation,
                MigrationReason: options.Required("--reason"),
                MigrationPurgePreview: previewElement.Clone())).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "migration_purged") ||
            !TryWorkspaceObject(result.Reply, "migrationPurgeResult", out var purged))
        {
            WriteServiceError(result);
            return 4;
        }

        Console.WriteLine(
            $"MIGRATION PURGED purge={DisplayText(purged, "purgeId")} " +
            $"legacy={DisplayText(purged, "legacyId")} node={DisplayText(purged, "nodeId")} " +
            $"canonicalPurge={DisplayText(purged, "canonicalPurgeId")} " +
            $"deleted={purged.GetProperty("deletedCanonicalIds").GetArrayLength().ToString(CultureInfo.InvariantCulture)} " +
            $"workspaceRemoved={DisplayText(purged, "workspaceNodeRemoved").ToLowerInvariant()} " +
            $"mapRemoved={DisplayText(purged, "mapEntryRemoved").ToLowerInvariant()} " +
            $"generation={DisplayText(purged, "finalGeneration")} " +
            $"decisionApplied={DisplayText(purged, "decisionApplied").ToLowerInvariant()}");
        Console.WriteLine(
            "MIGRATION PURGE DISCLOSURE owner-controlled canonical records, the workspace node, retained revisions and the reverse-map entry were erased from this vault and reserved in the durable purge ledger. Retained encrypted backups keep ciphertext until their own retention expires; a restore re-applies the ledger so no purged id returns. Generated passage index and embeddings are invalidated rebuildable derivatives, never a second truth. Original session files, earlier plaintext exports and agent-local copies stay outside Meta Brain's control and were not opened, changed or recalled.");
        return 0;
    }

    /// <summary>
    /// S18-T4 resumes an interrupted cross-representation purge from its
    /// durable canonical and workspace reservations; every step is idempotent.
    /// </summary>
    private static async Task<int> MigrationPurgeResumeAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--legacy-id", "--node-id", "--confirm", "--reason", "--canonical-purge");
        if (!string.Equals(options.Required("--confirm"), "RESUME", StringComparison.Ordinal))
        {
            Console.Error.WriteLine(
                "ERROR resume_confirmation_required: a purge resume needs the typed RESUME confirmation; nothing was resumed.");
            return 4;
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerMigrationPurgeResumeOperation,
                MigrationLegacyId: options.Required("--legacy-id"),
                MigrationCanonicalPurgeId: options.Optional("--canonical-purge"),
                MigrationNodeId: options.Required("--node-id"),
                MigrationConfirmation: "RESUME",
                MigrationReason: options.Required("--reason"))).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "migration_purge_resumed") ||
            !TryWorkspaceObject(result.Reply, "migrationPurgeResult", out var purged))
        {
            WriteServiceError(result);
            return 4;
        }

        Console.WriteLine(
            $"MIGRATION PURGE RESUMED legacy={DisplayText(purged, "legacyId")} " +
            $"node={DisplayText(purged, "nodeId")} canonicalPurge={DisplayText(purged, "canonicalPurgeId")} " +
            $"workspaceRemoved={DisplayText(purged, "workspaceNodeRemoved").ToLowerInvariant()} " +
            $"mapRemoved={DisplayText(purged, "mapEntryRemoved").ToLowerInvariant()} " +
            $"decisionApplied={DisplayText(purged, "decisionApplied").ToLowerInvariant()}");
        return 0;
    }

    /// <summary>
    /// S18-T4 exact-byte original export with a provenance sidecar that labels
    /// generated representations; the destination must not already exist.
    /// </summary>
    private static async Task<int> MigrationExportAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--legacy-id", "--output-dir", "--confirm");
        if (!string.Equals(options.Required("--confirm"), "EXPORT", StringComparison.Ordinal))
        {
            Console.Error.WriteLine(
                "ERROR export_confirmation_required: an original export needs the typed EXPORT confirmation; nothing was written.");
            return 4;
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerMigrationExportOperation,
                MigrationLegacyId: options.Required("--legacy-id"),
                MigrationOutputDirectory: options.Required("--output-dir"),
                MigrationConfirmation: "EXPORT")).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "migration_exported") ||
            !TryWorkspaceObject(result.Reply, "migrationExportInfo", out var export))
        {
            WriteServiceError(result);
            return 4;
        }

        if (export.TryGetProperty("generatedLabels", out var labels) &&
            labels.ValueKind == JsonValueKind.Array)
        {
            foreach (var label in labels.EnumerateArray())
            {
                Console.WriteLine($"EXPORT GENERATED {label.GetString()}");
            }
        }

        Console.WriteLine(
            $"MIGRATION EXPORTED legacy={DisplayText(export, "legacyId")} " +
            $"node={DisplayText(export, "nodeId")} contentRevision={DisplayText(export, "contentRevision")} " +
            $"bytes={DisplayText(export, "length")} sha256={DisplayText(export, "sha256")} " +
            $"destination={JsonSerializer.Serialize(DisplayText(export, "outputDirectory"))}");
        Console.WriteLine($"EXPORT DISCLOSURE {DisplayText(export, "disclosure")}");
        return 0;
    }
    /// <summary>
    /// S12-T5 previews one irreversible purge of an encrypted tombstone's
    /// deletion group. The disclosure names the tombstone group, its retained
    /// revisions and bytes, the anchors it would erase, and the backup limit;
    /// it writes nothing and returns the token the act needs.
    /// </summary>
    private static async Task<int> WorkspacePurgePreviewAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--node-id");
        var controlPipe = ControlPipe(options);
        var nodeId = options.Required("--node-id");
        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceNodePurgePreviewOperation,
                nodeId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_purge_preview") ||
            !TryWorkspaceObject(result.Reply, "workspacePurgePreview", out var preview))
        {
            WriteServiceError(result);
            return 4;
        }

        var nodes = 0;
        if (preview.TryGetProperty("nodes", out var nodeList) && nodeList.ValueKind == JsonValueKind.Array)
        {
            foreach (var node in nodeList.EnumerateArray())
            {
                nodes++;
                Console.WriteLine(
                    $"TOMBSTONE id={DisplayText(node, "nodeId")} kind={DisplayText(node, "kind")} " +
                    $"parent={DisplayText(node, "parentId")} name={JsonSerializer.Serialize(GetWorkspaceName(node))} " +
                    $"revision={DisplayText(node, "revision")} contentRevision={DisplayText(node, "contentRevision")}");
            }
        }

        Console.WriteLine(
            $"PURGE PREVIEW id={DisplayText(preview, "nodeId")} deletion={DisplayText(preview, "deletionId")} " +
            $"revision={DisplayText(preview, "treeRevision")} nodes={nodes.ToString(CultureInfo.InvariantCulture)} " +
            $"contentRevisions={JsonNumberText(preview, "contentRevisions")} bytes={JsonNumberText(preview, "totalBytes")} " +
            $"anchors={JsonNumberText(preview, "anchors")} token={DisplayText(preview, "preview")}");
        Console.WriteLine(
            "PURGE DISCLOSURE this permanently removes the listed tombstones, their retained original bytes and their citation anchors " +
            "from this vault, and nothing can restore them here. The owner's reason and every purged identity are written to this vault's " +
            "encrypted purge ledger, the same durable record canonical purges use. Backups and plaintext exports taken before now still hold " +
            "their own copies; this act does not recall, erase or rewrite them. A later encrypted backup carries that ledger and a restore " +
            "re-applies it, so restoring such a backup cannot resurrect these ids. " +
            "Repeat with --expected-tree-revision <revision> --preview <token> --confirm PURGE --reason <text> to erase exactly this group.");
        return 0;
    }

    /// <summary>
    /// S12-T5 confirms one previewed purge. The typed PURGE confirmation, the
    /// owner's reason and the preview token are required before the request
    /// leaves the client; the service re-derives the preview and refuses a stale
    /// tree revision, group or retained-byte set.
    /// </summary>
    private static async Task<int> WorkspacePurgeAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--node-id", "--expected-tree-revision", "--preview", "--confirm", "--reason");
        var controlPipe = ControlPipe(options);
        var nodeId = options.Required("--node-id");
        var previewToken = options.Required("--preview");
        var confirmation = options.Required("--confirm");
        var reason = options.Optional("--reason");
        if (!string.Equals(confirmation, "PURGE", StringComparison.Ordinal) ||
            string.IsNullOrWhiteSpace(reason))
        {
            Console.Error.WriteLine(
                "ERROR " + WorkspaceErrorCodes.PurgeConfirmation +
                ": an irreversible workspace purge needs the typed PURGE confirmation, the preview token and the owner's reason; nothing was removed.");
            return 4;
        }

        if (!long.TryParse(options.Required("--expected-tree-revision"), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var treeRevision) || treeRevision < 0)
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceNodePurgeOperation,
                nodeId,
                WorkspaceTreeRevision: treeRevision,
                WorkspacePurgeToken: previewToken,
                WorkspacePurgeConfirmation: confirmation,
                WorkspacePurgeReason: reason)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_purged") ||
            !TryWorkspaceObject(result.Reply, "workspacePurge", out var purged))
        {
            WriteServiceError(result);
            return 4;
        }

        Console.WriteLine(
            $"PURGED id={DisplayText(purged, "nodeId")} deletion={DisplayText(purged, "deletionId")} " +
            $"purgeId={DisplayText(purged, "purgeId")} revision={DisplayText(purged, "workspaceRevision")} " +
            $"nodes={JsonNumberText(purged, "nodes")} " +
            $"contentRevisions={JsonNumberText(purged, "contentRevisions")} bytes={JsonNumberText(purged, "bytes")} " +
            $"anchors={JsonNumberText(purged, "anchors")}");
        Console.WriteLine(
            "PURGE LEDGER written: those ids are reserved in the vault's encrypted purge ledger; later backups carry it and a restore re-applies it.");
        return 0;
    }

    private static int WriteExportFolders(JsonElement preview)
    {
        if (!preview.TryGetProperty("folders", out var folders) || folders.ValueKind != JsonValueKind.Array)
        {
            return 0;
        }

        foreach (var folder in folders.EnumerateArray())
        {
            Console.WriteLine(
                $"FOLDER id={DisplayText(folder, "folderId")} path={JsonSerializer.Serialize(DisplayText(folder, "path"))}");
        }

        return folders.GetArrayLength();
    }

    private static int WriteExportFiles(JsonElement preview)
    {
        if (!preview.TryGetProperty("files", out var files) || files.ValueKind != JsonValueKind.Array)
        {
            return 0;
        }

        foreach (var file in files.EnumerateArray())
        {
            Console.WriteLine(
                $"FILE id={DisplayText(file, "fileId")} path={JsonSerializer.Serialize(DisplayText(file, "path"))} " +
                $"revision={DisplayText(file, "contentRevision")} bytes={DisplayText(file, "length")} " +
                $"sha256={DisplayText(file, "sha256")}");
        }

        return files.GetArrayLength();
    }

    private static int WriteExportAnchors(JsonElement preview)
    {
        if (!preview.TryGetProperty("anchors", out var anchors) || anchors.ValueKind != JsonValueKind.Array)
        {
            return 0;
        }

        foreach (var anchor in anchors.EnumerateArray())
        {
            WriteWorkspaceAnchor(anchor);
        }

        return anchors.GetArrayLength();
    }

    /// <summary>
    /// Reads one owner-chosen original file for an import or a revision. The
    /// same bounded envelope the service enforces is enforced here first, so a
    /// too-large file is a clear refusal instead of a cut-off request line.
    /// </summary>
    private static async Task<byte[]?> ReadWorkspaceInputAsync(string inputPath)
    {
        if (!File.Exists(inputPath))
        {
            Console.Error.WriteLine("ERROR input_file_missing");
            return null;
        }

        if (new FileInfo(inputPath).Length > WorkspaceMaximumContentBytes)
        {
            Console.Error.WriteLine("ERROR workspace_too_large");
            Console.Error.WriteLine("HINT one workspace act carries at most " + WorkspaceMaximumContentBytes.ToString(CultureInfo.InvariantCulture) + " original bytes in " + ProductInfo.Version + "; the file was not stored or modified.");
            return null;
        }

        var content = await File.ReadAllBytesAsync(inputPath).ConfigureAwait(false);
        if (content.Length > WorkspaceMaximumContentBytes)
        {
            CryptographicOperations.ZeroMemory(content);
            Console.Error.WriteLine("ERROR workspace_too_large");
            Console.Error.WriteLine("HINT one workspace act carries at most " + WorkspaceMaximumContentBytes.ToString(CultureInfo.InvariantCulture) + " original bytes in " + ProductInfo.Version + "; the file was not stored or modified.");
            return null;
        }

        return content;
    }

    private static bool TryWorkspaceObject(JsonElement reply, string property, out JsonElement value)
    {
        if (reply.ValueKind == JsonValueKind.Object &&
            reply.TryGetProperty(property, out value) &&
            value.ValueKind == JsonValueKind.Object)
        {
            return true;
        }

        value = default;
        return false;
    }

    private static string GetWorkspaceName(JsonElement node) =>
        node.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String
            ? name.GetString() ?? string.Empty
            : string.Empty;

    private static bool TryParseRevision(CommandOptions options, string name, out long revision) =>
        long.TryParse(options.Required(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out revision) && revision >= 0;

    private static async Task<int> AgentReadAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--session-file", "--operation", "--resource-id", "--resource-revision");
        var agentPipe = PipeName(options, "--agent-pipe");
        var sessionPath = options.Required("--session-file");
        var accessOperation = options.Required("--operation");
        var resourceId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId) ||
            (accessOperation is not ("resource.read" or "source.read" or
                WorkspaceFolderGrantAuthority.WorkspaceFileReadOperation)))
        {
            return Usage();
        }

        if (!long.TryParse(options.Required("--resource-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var resourceRevision) ||
            resourceRevision < 1)
        {
            return Usage();
        }

        string sessionToken;
        var agentOperation = accessOperation == "source.read"
            ? ServiceRequestHandler.AgentSourceReadOperation
            : ServiceRequestHandler.AgentResourceReadOperation;
        try
        {
            sessionToken = AgentSessionFile.Read(sessionPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR session_unreadable");
            return 3;
        }

        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                agentOperation,
                ResourceId: resourceId,
                SessionToken: sessionToken,
                AccessOperation: accessOperation,
                ResourceRevision: resourceRevision)).ConfigureAwait(false);
        if (!result.Success)
        {
            WriteServiceError(result);
            return 3;
        }
        if (accessOperation == "source.read")
        {
            if (!HasStatus(result.Reply, "source"))
            {
                WriteServiceError(result);
                return 4;
            }

            PrintRegisteredSource(result.Reply);
            return 0;
        }

        if (!HasStatus(result.Reply, "content") ||
            !result.Reply.TryGetProperty("contentBase64", out var content) ||
            content.ValueKind != JsonValueKind.String)
        {
            WriteServiceError(result);
            return 4;
        }

        var bytes = Convert.FromBase64String(content.GetString() ?? string.Empty);
        try
        {
            // Intentional agent retrieval: stream the exact approved bytes on stdout
            // framed as base64 between markers so the byte stream survives any text
            // stdout decoding. No automatic plaintext file is created; denials stay
            // on stderr. The MCP bridge decodes this frame back to exact bytes.
            Console.WriteLine("AGENT-BODY-BEGIN");
            Console.WriteLine(Convert.ToBase64String(bytes));
            Console.WriteLine("AGENT-BODY-END");
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }
    /// <summary>
    /// S4-T3 scoped item detail over the agent channel: the approved revision
    /// is required and the item grant (memory.read) authorizes only this path.
    /// The reply renders the exact approved snapshot body with its stored
    /// citation anchors plus current/superseded/unknown availability warnings;
    /// raw registry, snapshot, or relation content is never opened here, and a
    /// source-only grant cannot read through this command.
    /// </summary>
    private static async Task<int> AgentMemoryReadAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--session-file", "--resource-id", "--resource-revision");
        var agentPipe = PipeName(options, "--agent-pipe");
        var sessionPath = options.Required("--session-file");
        var resourceId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId))
        {
            return Usage();
        }

        if (!long.TryParse(options.Required("--resource-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var resourceRevision) ||
            resourceRevision < 1)
        {
            return Usage();
        }

        string sessionToken;
        try
        {
            sessionToken = AgentSessionFile.Read(sessionPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR session_unreadable");
            return 3;
        }

        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.AgentMemoryReadOperation,
                ResourceId: resourceId,
                SessionToken: sessionToken,
                AccessOperation: ServiceRequestHandler.MemoryReadOperation,
                ResourceRevision: resourceRevision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "memory"))
        {
            WriteServiceError(result);
            return 3;
        }

        PrintMemoryItem(result.Reply);
        return 0;
    }

    /// <summary>
    /// S4-T3 scoped source expansion over the agent channel: only an explicit
    /// source.read grant on the exact source ID/revision authorizes this path.
    /// An item-only grant (memory.read) denies here even when the item cites
    /// the source, so readable detail never implies raw/source expansion.
    /// </summary>
    private static async Task<int> AgentSourceReadAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--session-file", "--resource-id", "--resource-revision");
        var agentPipe = PipeName(options, "--agent-pipe");
        var sessionPath = options.Required("--session-file");
        var resourceId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId))
        {
            return Usage();
        }

        if (!long.TryParse(options.Required("--resource-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var resourceRevision) ||
            resourceRevision < 1)
        {
            return Usage();
        }

        string sessionToken;
        try
        {
            sessionToken = AgentSessionFile.Read(sessionPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR session_unreadable");
            return 3;
        }

        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.AgentSourceReadOperation,
                ResourceId: resourceId,
                SessionToken: sessionToken,
                AccessOperation: ServiceRequestHandler.SourceReadOperation,
                ResourceRevision: resourceRevision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "source"))
        {
            WriteServiceError(result);
            return 3;
        }

        PrintRegisteredSource(result.Reply);
        return 0;
    }

    /// <summary>
    /// S4-T3 scoped snapshot expansion over the agent channel: only an explicit
    /// source.snapshot.read grant on the exact snapshot ID/revision authorizes
    /// this path. Neither an item grant nor a source-reference grant satisfies
    /// it, so preserved bytes are never reachable through detail alone.
    /// </summary>
    private static async Task<int> AgentSourceSnapshotReadAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--session-file", "--snapshot-id", "--snapshot-revision");
        var agentPipe = PipeName(options, "--agent-pipe");
        var sessionPath = options.Required("--session-file");
        var snapshotId = options.Required("--snapshot-id");
        if (!SourceSnapshotIds.IsSnapshotId(snapshotId))
        {
            return Usage();
        }

        if (!long.TryParse(options.Required("--snapshot-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var snapshotRevision) ||
            snapshotRevision < 1)
        {
            return Usage();
        }

        string sessionToken;
        try
        {
            sessionToken = AgentSessionFile.Read(sessionPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR session_unreadable");
            return 3;
        }

        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.AgentSourceSnapshotReadOperation,
                ResourceId: snapshotId,
                SessionToken: sessionToken,
                AccessOperation: ServiceRequestHandler.SourceSnapshotReadOperation,
                ResourceRevision: snapshotRevision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "source_snapshot") ||
            !result.Reply.TryGetProperty("sourceSnapshot", out var snapshot) ||
            snapshot.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        if (!snapshot.TryGetProperty("contentBase64", out var content) ||
            content.ValueKind != JsonValueKind.String)
        {
            Console.Error.WriteLine("ERROR source_snapshot_unavailable");
            return 4;
        }

        PrintSourceSnapshot(result.Reply);
        var bytes = Convert.FromBase64String(content.GetString() ?? string.Empty);
        try
        {
            // The exact preserved bytes ride the same framed text stdout as agent-read
            // so scoped agents (and the MCP bridge) restore them losslessly; no
            // plaintext file is created and denials stay on stderr.
            Console.WriteLine("AGENT-BODY-BEGIN");
            Console.WriteLine(Convert.ToBase64String(bytes));
            Console.WriteLine("AGENT-BODY-END");
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }



    private static async Task<int> WriteAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--zone-id", "--expected-revision", "--input-file");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        var zoneId = options.Required("--zone-id");
        var inputPath = options.Required("--input-file");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId) || !ServiceSettingsLoader.IsSafeIdentifier(zoneId))
        {
            return Usage();
        }

        if (!long.TryParse(options.Required("--expected-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var expectedRevision) ||
            expectedRevision < 0)
        {
            return Usage();
        }

        var content = await File.ReadAllBytesAsync(inputPath).ConfigureAwait(false);
        try
        {
            if (content.Length is <= 0 or > 1024 * 1024)
            {
                Console.Error.WriteLine("ERROR invalid_resource_size");
                return 4;
            }

            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.ResourceWriteOperation,
                    resourceId, zoneId, ContentBase64: Convert.ToBase64String(content), ResourceRevision: expectedRevision)).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "written"))
            {
                WriteServiceError(result);
                return 4;
            }

            var revision = result.Reply.TryGetProperty("resourceRevision", out var value) ? value.GetInt64() : 0;
            Console.WriteLine($"WRITE stored revision={revision}");
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }
    // S9-T3 friendly capture: --body/--title/... build the exact draft the
    // memory service reads, so the owner never assembles raw JSON. The exact
    // draft file (--input-file) stays available as the advanced path for
    // owner-owned data. UTC instants require an explicit offset; citations
    // pin id@revision with an optional :start-end span; unknown stays unknown
    // and is never fabricated into a verified value.
    private static async Task<int> MemoryCreateAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--zone-id", "--input-file",
            "--body", "--kind", "--author", "--method", "--evidence", "--level", "--title",
            "--occurred-utc", "--project", "--environment", "--version", "--cite");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        var zoneId = options.Required("--zone-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId) || !ServiceSettingsLoader.IsSafeIdentifier(zoneId))
        {
            return Usage();
        }

        var content = await ReadMemoryDraftAsync(options).ConfigureAwait(false);
        if (content is null)
        {
            return Usage();
        }

        try
        {
            if (content.Length is <= 0 or > 1024 * 1024)
            {
                Console.Error.WriteLine("ERROR invalid_memory_size");
                return 4;
            }

            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.MemoryCreateOperation,
                    resourceId, zoneId, ContentBase64: Convert.ToBase64String(content))).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "memory_created"))
            {
                WriteServiceError(result);
                return 4;
            }

            var revision = result.Reply.TryGetProperty("resourceRevision", out var value) ? value.GetInt64() : 0;
            PrintMemoryItem(result.Reply);
            Console.WriteLine($"MEMORY stored revision={revision}");
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }

    private static async Task<int> MemoryReviseAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--zone-id", "--expected-revision", "--input-file",
            "--body", "--kind", "--author", "--method", "--evidence", "--level", "--title",
            "--occurred-utc", "--project", "--environment", "--version", "--cite");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        var zoneId = options.Required("--zone-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId) || !ServiceSettingsLoader.IsSafeIdentifier(zoneId))
        {
            return Usage();
        }

        if (!long.TryParse(options.Required("--expected-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var expectedRevision) ||
            expectedRevision < 1)
        {
            return Usage();
        }

        var content = await ReadMemoryDraftAsync(options).ConfigureAwait(false);
        if (content is null)
        {
            return Usage();
        }

        try
        {
            if (content.Length is <= 0 or > 1024 * 1024)
            {
                Console.Error.WriteLine("ERROR invalid_memory_size");
                return 4;
            }

            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.MemoryReviseOperation,
                    resourceId, zoneId, ContentBase64: Convert.ToBase64String(content), ResourceRevision: expectedRevision)).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "memory_revised"))
            {
                WriteServiceError(result);
                return 4;
            }

            var revision = result.Reply.TryGetProperty("resourceRevision", out var value) ? value.GetInt64() : 0;
            PrintMemoryItem(result.Reply);
            Console.WriteLine($"MEMORY stored revision={revision}");
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }

    private static async Task<int> MemoryImportAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--zone-id", "--expected-revision", "--input-file");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        var zoneId = options.Required("--zone-id");
        var inputPath = options.Required("--input-file");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId) || !ServiceSettingsLoader.IsSafeIdentifier(zoneId))
        {
            return Usage();
        }

        if (!long.TryParse(options.Required("--expected-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var expectedRevision) ||
            expectedRevision < 0)
        {
            return Usage();
        }

        var content = await File.ReadAllBytesAsync(inputPath).ConfigureAwait(false);
        try
        {
            if (content.Length is <= 0 or > 1024 * 1024)
            {
                Console.Error.WriteLine("ERROR invalid_memory_size");
                return 4;
            }

            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.MemoryImportOperation,
                    resourceId, zoneId, ContentBase64: Convert.ToBase64String(content), ResourceRevision: expectedRevision)).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "memory_imported"))
            {
                WriteServiceError(result);
                return 4;
            }

            var revision = result.Reply.TryGetProperty("resourceRevision", out var value) ? value.GetInt64() : 0;
            PrintMemoryItem(result.Reply);
            Console.WriteLine($"MEMORY stored revision={revision}");
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }

    private static async Task<int> MemoryReadAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--resource-revision");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId))
        {
            return Usage();
        }

        long? revision = null;
        if (options.Optional("--resource-revision") is { } revisionText)
        {
            if (!long.TryParse(revisionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed < 1)
            {
                return Usage();
            }

            revision = parsed;
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.MemoryReadOperation,
                ResourceId: resourceId, ResourceRevision: revision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "memory"))
        {
            WriteServiceError(result);
            return 3;
        }

        PrintMemoryItem(result.Reply);
        return 0;
    }

    /// <summary>
    /// S4-T4 owner feedback create: append-only usage data over the owner
    /// channel. The draft names the seen target and the verdict; nothing here
    /// edits the target, upgrades evidence, or rewrites beliefs.
    /// </summary>
    private static async Task<int> FeedbackCreateAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--zone-id", "--input-file",
            "--target", "--kind", "--note", "--method");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        var zoneId = options.Required("--zone-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId) || !ServiceSettingsLoader.IsSafeIdentifier(zoneId))
        {
            return Usage();
        }

        var content = await ReadFeedbackDraftAsync(options).ConfigureAwait(false);
        if (content is null)
        {
            return Usage();
        }

        try
        {
            if (content.Length is <= 0 or > 1024 * 1024)
            {
                Console.Error.WriteLine("ERROR invalid_feedback_size");
                return 4;
            }

            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.FeedbackCreateOperation,
                    resourceId, zoneId, ContentBase64: Convert.ToBase64String(content))).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "feedback_created"))
            {
                WriteServiceError(result);
                return 4;
            }

            var revision = result.Reply.TryGetProperty("resourceRevision", out var value) ? value.GetInt64() : 0;
            PrintFeedback(result.Reply);
            Console.WriteLine($"FEEDBACK stored revision={revision}");
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }

    /// <summary>
    /// S4-T4 owner feedback read: the stored record at the pinned revision.
    /// </summary>
    private static async Task<int> FeedbackReadAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--resource-revision");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId))
        {
            return Usage();
        }

        long? revision = null;
        if (options.Optional("--resource-revision") is { } revisionText)
        {
            if (!long.TryParse(revisionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed < 1)
            {
                return Usage();
            }

            revision = parsed;
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.FeedbackReadOperation,
                ResourceId: resourceId, ResourceRevision: revision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "feedback"))
        {
            WriteServiceError(result);
            return 3;
        }

        PrintFeedback(result.Reply);
        return 0;
    }

    private static void PrintFeedback(JsonElement reply)
    {
        if (!reply.TryGetProperty("feedback", out var feedback) || feedback.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        Console.WriteLine($"FEEDBACK id={JsonValueText(feedback, "id")} zone={JsonValueText(feedback, "zoneId")} revision={JsonValueText(feedback, "revision")} target={JsonValueText(feedback, "targetResourceId")} targetRevision={JsonValueText(feedback, "targetRevision")} kind={JsonValueText(feedback, "kind")} executor={JsonValueText(feedback, "executor")} method={JsonValueText(feedback, "creationMethod")} recordedUtc={JsonValueText(feedback, "recordedAtUtc")}");
        if (feedback.TryGetProperty("note", out var note) && note.ValueKind == JsonValueKind.String)
        {
            Console.WriteLine($"note={note.GetString()}");
        }
    }

    /// <summary>
    /// S4-T5 owner proposal read: the stored pending proposal at the pinned
    /// revision. The render names the inbox destination, the revise subject
    /// and its exact revision precondition, the proposed item content with
    /// its cited sources, the executor beside the declared authorship, and
    /// the recorded user-confirmation claim (a claim, never evidence), so
    /// the owner review surface sees exactly what the agent proposed.
    /// </summary>
    private static async Task<int> ProposalReadAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--resource-revision");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId))
        {
            return Usage();
        }

        long? revision = null;
        if (options.Optional("--resource-revision") is { } revisionText)
        {
            if (!long.TryParse(revisionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed < 1)
            {
                return Usage();
            }

            revision = parsed;
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.ProposalReadOperation,
                ResourceId: resourceId, ResourceRevision: revision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "proposal"))
        {
            WriteServiceError(result);
            return 3;
        }

        PrintProposal(result.Reply);
        return 0;
    }

    /// <summary>
    /// S4-T5 owner inbox listing: lean proposal identities from the
    /// encrypted manifest (ID, live revision, owning zone). Pending content
    /// stays on the exact proposal read.
    /// </summary>
    private static async Task<int> ProposalListAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var controlPipe = ControlPipe(options);
        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.ProposalListOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "proposals"))
        {
            WriteServiceError(result);
            return 3;
        }

        if (!result.Reply.TryGetProperty("proposals", out var proposals) ||
            proposals.ValueKind != JsonValueKind.Array ||
            proposals.GetArrayLength() == 0)
        {
            Console.WriteLine("PROPOSALS none");
            return 0;
        }

        foreach (var proposal in proposals.EnumerateArray())
        {
            Console.WriteLine($"PROPOSAL id={JsonValueText(proposal, "id")} revision={JsonValueText(proposal, "revision")} zone={JsonValueText(proposal, "zoneId")}");
        }

        return 0;
    }

    /// <summary>
    /// S6-T5 owner declassification preview: the exact sanitized content the
    /// shared zone would receive beside the private pins it would stand on.
    /// The request file carries the pins and the sanitized item draft;
    /// redirected output is refused for body display, like request preview.
    /// </summary>
    private static async Task<int> DeclassifyPreviewAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--destination-id", "--destination-zone", "--input-file");
        var controlPipe = ControlPipe(options);
        var destinationId = options.Required("--destination-id");
        var destinationZone = options.Required("--destination-zone");
        var inputPath = options.Required("--input-file");
        if (!ServiceSettingsLoader.IsSafeIdentifier(destinationId) || !ServiceSettingsLoader.IsSafeIdentifier(destinationZone))
        {
            return Usage();
        }

        var content = await File.ReadAllBytesAsync(inputPath).ConfigureAwait(false);
        try
        {
            if (content.Length is <= 0 or > 1024 * 1024)
            {
                Console.Error.WriteLine("ERROR invalid_declassify_size");
                return 4;
            }

            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerDeclassifyPreviewOperation,
                    ResourceId: destinationId, ZoneId: destinationZone, ContentBase64: Convert.ToBase64String(content))).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "declassify_preview") ||
                !result.Reply.TryGetProperty("declassifyPreview", out var preview) ||
                preview.ValueKind != JsonValueKind.Object)
            {
                WriteServiceError(result);
                return 3;
            }

            PrintDeclassifyPreview(result.Reply);
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }

    private static async Task<int> DeclassifyPublishAsync(CommandOptions options, bool fromProposal)
    {
        if (fromProposal)
        {
            options.RequireOnly("--control-pipe", "--resource-id", "--resource-revision", "--destination-id", "--destination-zone", "--input-file");
        }
        else
        {
            options.RequireOnly("--control-pipe", "--destination-id", "--destination-zone", "--input-file");
        }

        var controlPipe = ControlPipe(options);
        var inputPath = options.Required("--input-file");
        string? destinationId = options.Required("--destination-id");
        string? destinationZone = options.Required("--destination-zone");
        string? proposalId = fromProposal ? options.Required("--resource-id") : null;
        long proposalRevision = 0;
        if (fromProposal)
        {
            if (!long.TryParse(options.Required("--resource-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out proposalRevision) || proposalRevision < 1)
            {
                return Usage();
            }
        }

        if ((destinationId is not null && !ServiceSettingsLoader.IsSafeIdentifier(destinationId)) ||
            (destinationZone is not null && !ServiceSettingsLoader.IsSafeIdentifier(destinationZone)) ||
            (proposalId is not null && !ServiceSettingsLoader.IsSafeIdentifier(proposalId)))
        {
            return Usage();
        }

        var content = await File.ReadAllBytesAsync(inputPath).ConfigureAwait(false);
        try
        {
            if (content.Length is <= 0 or > 1024 * 1024)
            {
                Console.Error.WriteLine("ERROR invalid_declassify_size");
                return 4;
            }

            Console.WriteLine(fromProposal
                ? $"DECLASSIFY PROPOSAL PREVIEW proposal={proposalId} revision={proposalRevision}: only the exact sanitized content in the input file will enter the shared zone; private lineage stays encrypted. The published shared copy carries no citations: no private identifier, locator, span, title, name or backlink crosses into shared readability."
                : $"DECLASSIFY PREVIEW destination={destinationId} zone={destinationZone}: only the exact sanitized content in the input file will enter the shared zone; private lineage stays encrypted. The published shared copy carries no citations: no private identifier, locator, span, title, name or backlink crosses into shared readability.");
            if (!Console.IsInputRedirected)
            {
                Console.Write("Type PUBLISH to approve this exact shared content: ");
            }

            if (!string.Equals(Console.ReadLine(), "PUBLISH", StringComparison.Ordinal))
            {
                Console.WriteLine("CANCELLED; shared zone unchanged");
                return 3;
            }
            byte[] payload = content;
            bool wrapped = false;
            try
            {
                if (fromProposal)
                {
                    payload = WrapDeclassifyProposalBody(destinationId!, destinationZone!, content);
                    wrapped = true;
                }

                var request = fromProposal
                    ? new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerDeclassifyProposalPublishOperation,
                        ResourceId: proposalId, ResourceRevision: proposalRevision, ContentBase64: Convert.ToBase64String(payload))
                    : new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerDeclassifyPublishOperation,
                        ResourceId: destinationId, ZoneId: destinationZone, ContentBase64: Convert.ToBase64String(payload));
                var result = await InvokeOwnerAsync(controlPipe, request).ConfigureAwait(false);
                if (!result.Success || !HasStatus(result.Reply, "declassified"))
                {
                    WriteServiceError(result);
                    return 3;
                }

                PrintDeclassify(result.Reply);
                return 0;
            }
            finally
            {
                if (wrapped)
                {
                    CryptographicOperations.ZeroMemory(payload);
                }
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }


    private static void PrintDeclassifyPreview(JsonElement reply)
    {
        if (!reply.TryGetProperty("declassifyPreview", out var preview) || preview.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        Console.WriteLine($"DECLASSIFY PREVIEW destination={JsonValueText(preview, "destinationResourceId")} zone={JsonValueText(preview, "destinationZoneId")} pinsCurrent={JsonValueText(preview, "pinsCurrent")}");
        if (preview.TryGetProperty("pins", out var pins) && pins.ValueKind == JsonValueKind.Array)
        {
            foreach (var pin in pins.EnumerateArray())
            {
                Console.WriteLine($"pin id={JsonValueText(pin, "resourceId")} revision={JsonValueText(pin, "revision")}");
            }
        }

        if (preview.TryGetProperty("mismatchedResourceIds", out var mismatched) && mismatched.ValueKind == JsonValueKind.Array)
        {
            foreach (var id in mismatched.EnumerateArray())
            {
                if (id.ValueKind == JsonValueKind.String)
                {
                    Console.WriteLine($"mismatched pin id={id.GetString()}");
                }
            }
        }

        if (preview.TryGetProperty("item", out var item) && item.ValueKind == JsonValueKind.Object)
        {
            Console.WriteLine($"SANITIZED kind={JsonValueText(item, "kind")} author={JsonValueText(item, "author")} method={JsonValueText(item, "creationMethod")} evidence={JsonValueText(item, "evidence")} level={JsonValueText(item, "level")}");
            Console.WriteLine($"title={JsonValueText(item, "title")}");
            Console.WriteLine($"body={JsonValueText(item, "body")}");
            if (item.TryGetProperty("sources", out var sources) && sources.ValueKind == JsonValueKind.Array)
            {
                Console.WriteLine($"shared citations={sources.GetArrayLength()} (a sanitized copy must carry zero)");
            }
        }
    }

    private static byte[] WrapDeclassifyProposalBody(string destinationId, string destinationZone, byte[] itemJson)
    {
        var preamble = StripCliPreamble(itemJson);
        var offset = itemJson.Length - preamble.Length;
        using var document = JsonDocument.Parse(new ReadOnlyMemory<byte>(itemJson, offset, preamble.Length));
        var wrapper = new
        {
            destinationResourceId = destinationId,
            destinationZoneId = destinationZone,
            item = document.RootElement.Clone()
        };
        var bytes = JsonSerializer.SerializeToUtf8Bytes(wrapper, JsonOptions);
        if (bytes.Length is <= 0 or > 1024 * 1024)
        {
            CryptographicOperations.ZeroMemory(bytes);
            throw new ArgumentException("The sanitized shared content exceeds its storage limit.");
        }

        return bytes;
    }

    private static ReadOnlySpan<byte> StripCliPreamble(byte[] json) =>
        json.Length >= 3 && json[0] == 0xEF && json[1] == 0xBB && json[2] == 0xBF
            ? new ReadOnlySpan<byte>(json, 3, json.Length - 3)
            : json;


    private static void PrintDeclassify(JsonElement reply)
    {
        if (!reply.TryGetProperty("declassify", out var published) || published.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        if (reply.TryGetProperty("memoryItem", out var item) && item.ValueKind == JsonValueKind.Object)
        {
            PrintMemoryItemElement(item);
            Console.WriteLine($"shared citations={SharedCitationCount(item)} (a sanitized copy must carry zero)");
        }

        Console.WriteLine($"DECLASSIFIED destination={JsonValueText(published, "destinationResourceId")} revision={JsonValueText(published, "destinationRevision")} lifecycle={JsonValueText(published, "lifecycleRevision")} applied={JsonValueText(published, "decisionApplied")}");

        if (published.TryGetProperty("lineageRelationIds", out var lineage) && lineage.ValueKind == JsonValueKind.Array)
        {
            foreach (var id in lineage.EnumerateArray())
            {
                if (id.ValueKind == JsonValueKind.String)
                {
                    Console.WriteLine($"lineage relation={id.GetString()}");
                }
            }
        }
    }
    private static int SharedCitationCount(JsonElement item)
    {
        if (item.TryGetProperty("citations", out var citations) && citations.ValueKind == JsonValueKind.Array)
        {
            return citations.GetArrayLength();
        }

        if (item.TryGetProperty("sources", out var sources) && sources.ValueKind == JsonValueKind.Array)
        {
            return sources.GetArrayLength();
        }

        return 0;
    }



    private static void PrintProposal(JsonElement reply)
    {
        if (!reply.TryGetProperty("proposal", out var proposal) || proposal.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        Console.WriteLine($"PROPOSAL id={JsonValueText(proposal, "id")} zone={JsonValueText(proposal, "zoneId")} revision={JsonValueText(proposal, "revision")} kind={JsonValueText(proposal, "kind")} destination={JsonValueText(proposal, "destinationResourceId")} destinationRevision={JsonValueText(proposal, "destinationRevision")} executor={JsonValueText(proposal, "executor")} recordedUtc={JsonValueText(proposal, "recordedAtUtc")} idempotencyKey={JsonValueText(proposal, "idempotencyKey")} userConfirmedClaim={JsonFlagText(proposal, "claimedUserConfirmed")}");
        if (proposal.TryGetProperty("subjectResourceId", out var subject) && subject.ValueKind == JsonValueKind.String)
        {
            Console.WriteLine($"subject={subject.GetString()} subjectRevision={JsonValueText(proposal, "subjectRevision")}");
        }

        if (proposal.TryGetProperty("payloadHash", out var hash) && hash.ValueKind == JsonValueKind.String)
        {
            Console.WriteLine($"payloadHash={hash.GetString()}");
        }

        if (proposal.TryGetProperty("item", out var item) && item.ValueKind == JsonValueKind.Object)
        {
            Console.WriteLine($"ITEM kind={JsonValueText(item, "kind")} author={JsonValueText(item, "author")} executorDeclaredMethod={JsonValueText(item, "creationMethod")} evidence={JsonValueText(item, "evidence")} level={JsonValueText(item, "level")}");
            if (item.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String)
            {
                Console.WriteLine($"title={title.GetString()}");
            }

            Console.WriteLine($"body={JsonValueText(item, "body")}");
            Console.WriteLine($"time occurred={JsonValueText(item, "occurredAtUtc")} recorded={JsonValueText(item, "recordedAtUtc")}");
            if (item.TryGetProperty("applicability", out var applicability) && applicability.ValueKind == JsonValueKind.Object)
            {
                Console.WriteLine($"applicability project={JsonValueText(applicability, "project")} environment={JsonValueText(applicability, "environment")} version={JsonValueText(applicability, "version")}");
            }

            if (item.TryGetProperty("sources", out var sources) && sources.ValueKind == JsonValueKind.Array)
            {
                foreach (var source in sources.EnumerateArray())
                {
                    var span = source.TryGetProperty("span", out var spanValue) && spanValue.ValueKind == JsonValueKind.Object
                        ? $"{JsonValueText(spanValue, "start")}-{JsonValueText(spanValue, "end")}"
                        : "none";
                    Console.WriteLine($"reference id={JsonValueText(source, "sourceId")} revision={JsonValueText(source, "sourceRevision")} span={span} availability={JsonValueText(source, "availability")}");
                }
            }
        }

        if (proposal.TryGetProperty("citationReview", out var citationReview) && citationReview.ValueKind == JsonValueKind.Object)
        {
            Console.WriteLine(
                $"CITATIONS state={JsonValueText(citationReview, "state")} " +
                $"reasons=[{JsonStringList(citationReview, "reasons")}] stale=[{JsonStringList(citationReview, "staleSourceIds")}]");
        }
    }

    private static string JsonStringList(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Array
            ? string.Join(",", value.EnumerateArray()
                .Where(item => item.ValueKind == JsonValueKind.String)
                .Select(item => item.GetString()))
            : string.Empty;

    private static void PrintMemoryItem(JsonElement reply)
    {
        if (!reply.TryGetProperty("memoryItem", out var item) || item.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        PrintMemoryItemElement(item);
    }

    /// <summary>
    /// Prints one memory item projection element, wherever it was served from
    /// (a live read or a retained historical revision). Citations render the
    /// stored anchors with their honest current/superseded/unknown status and
    /// warnings; without a citations projection the stored sources still show
    /// their anchors verbatim so older replies keep rendering.
    /// </summary>
    private static void PrintMemoryItemElement(JsonElement item)
    {
        Console.WriteLine($"MEMORY id={JsonValueText(item, "id")} zone={JsonValueText(item, "zoneId")} revision={JsonValueText(item, "revision")} kind={JsonValueText(item, "kind")} author={JsonValueText(item, "author")} executor={JsonValueText(item, "executor")} method={JsonValueText(item, "creationMethod")} evidence={JsonValueText(item, "evidence")} level={JsonValueText(item, "level")}");
        if (item.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String)
        {
            Console.WriteLine($"title={title.GetString()}");
        }

        Console.WriteLine($"body={JsonValueText(item, "body")}");
        if (item.TryGetProperty("citations", out var citations) && citations.ValueKind == JsonValueKind.Array && citations.GetArrayLength() > 0)
        {
            foreach (var citation in citations.EnumerateArray())
            {
                var span = citation.TryGetProperty("span", out var spanValue) && spanValue.ValueKind == JsonValueKind.Object
                    ? $"{JsonValueText(spanValue, "start")}-{JsonValueText(spanValue, "end")}"
                    : "none";
                Console.WriteLine(
                    $"citation id={JsonValueText(citation, "sourceId")} revision={JsonValueText(citation, "sourceRevision")} span={span} status={JsonValueText(citation, "status")} availability={JsonValueText(citation, "availability")} warning={JsonValueText(citation, "warning")}");
            }
        }
        else if (item.TryGetProperty("sources", out var sources) && sources.ValueKind == JsonValueKind.Array)
        {
            foreach (var source in sources.EnumerateArray())
            {
                var span = source.TryGetProperty("span", out var spanValue) && spanValue.ValueKind == JsonValueKind.Object
                    ? $"{JsonValueText(spanValue, "start")}-{JsonValueText(spanValue, "end")}"
                    : "none";
                Console.WriteLine(
                    $"source id={JsonValueText(source, "sourceId")} locator={JsonValueText(source, "locator")} availability={JsonValueText(source, "availability")} revision={JsonValueText(source, "sourceRevision")} span={span}");
            }
        }

        if (item.TryGetProperty("warnings", out var warnings) && warnings.ValueKind == JsonValueKind.Array)
        {
            foreach (var warning in warnings.EnumerateArray())
            {
                if (warning.ValueKind == JsonValueKind.String)
                {
                    Console.WriteLine($"warning={warning.GetString()}");
                }
            }
        }
    }

    private static async Task<int> SourceCreateAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--zone-id", "--input-file",
            "--title", "--locator", "--version", "--availability", "--author", "--method", "--text");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        var zoneId = options.Required("--zone-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId) || !ServiceSettingsLoader.IsSafeIdentifier(zoneId))
        {
            return Usage();
        }

        var content = await ReadSourceDraftAsync(options).ConfigureAwait(false);
        if (content is null)
        {
            return Usage();
        }

        try
        {
            if (content.Length is <= 0 or > 1024 * 1024)
            {
                Console.Error.WriteLine("ERROR invalid_source_size");
                return 4;
            }

            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.SourceCreateOperation,
                    resourceId, zoneId, ContentBase64: Convert.ToBase64String(content))).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "source_created"))
            {
                WriteServiceError(result);
                return 4;
            }

            var revision = result.Reply.TryGetProperty("resourceRevision", out var value) ? value.GetInt64() : 0;
            PrintRegisteredSource(result.Reply);
            Console.WriteLine($"SOURCE stored revision={revision}");
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }

    private static async Task<int> SourceReviseAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--zone-id", "--expected-revision", "--input-file",
            "--title", "--locator", "--version", "--availability", "--author", "--method", "--text");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        var zoneId = options.Required("--zone-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId) || !ServiceSettingsLoader.IsSafeIdentifier(zoneId))
        {
            return Usage();
        }

        if (!long.TryParse(options.Required("--expected-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var expectedRevision) ||
            expectedRevision < 1)
        {
            return Usage();
        }

        var content = await ReadSourceDraftAsync(options).ConfigureAwait(false);
        if (content is null)
        {
            return Usage();
        }

        try
        {
            if (content.Length is <= 0 or > 1024 * 1024)
            {
                Console.Error.WriteLine("ERROR invalid_source_size");
                return 4;
            }

            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.SourceReviseOperation,
                    resourceId, zoneId, ContentBase64: Convert.ToBase64String(content), ResourceRevision: expectedRevision)).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "source_revised"))
            {
                WriteServiceError(result);
                return 4;
            }

            var revision = result.Reply.TryGetProperty("resourceRevision", out var value) ? value.GetInt64() : 0;
            PrintRegisteredSource(result.Reply);
            Console.WriteLine($"SOURCE stored revision={revision}");
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }

    private static async Task<int> SourceReadAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--resource-revision");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId))
        {
            return Usage();
        }

        long? revision = null;
        if (options.Optional("--resource-revision") is { } revisionText)
        {
            if (!long.TryParse(revisionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed < 1)
            {
                return Usage();
            }

            revision = parsed;
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.SourceReadOperation,
                ResourceId: resourceId, ResourceRevision: revision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "source"))
        {
            WriteServiceError(result);
            return 3;
        }

        PrintRegisteredSource(result.Reply);
        return 0;
    }

    private static void PrintRegisteredSource(JsonElement reply)
    {
        if (!reply.TryGetProperty("source", out var source) || source.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        Console.WriteLine($"SOURCE id={JsonValueText(source, "id")} zone={JsonValueText(source, "zoneId")} revision={JsonValueText(source, "revision")} executor={JsonValueText(source, "executor")} method={JsonValueText(source, "creationMethod")} author={JsonValueText(source, "author")} availability={JsonValueText(source, "availability")}");
        if (source.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String)
        {
            Console.WriteLine($"title={title.GetString()}");
        }

        if (source.TryGetProperty("capturedAtUtc", out var capturedAt) && capturedAt.ValueKind == JsonValueKind.String)
        {
            Console.WriteLine($"capturedUtc={capturedAt.GetString()}");
        }

        Console.WriteLine($"locator={JsonValueText(source, "locator")} version={JsonValueText(source, "version")}");
    }

    /// <summary>
    /// S3-T4 research capture: the verbatim unstructured text plus its zone is
    /// persisted encrypted before any structuring job, with optional
    /// owner-supplied title/URL/author/date. The text travels through a file,
    /// is never echoed back, and a locked vault answers vault_locked without
    /// writing anything. The date is parsed here so a malformed value fails
    /// as usage instead of reaching the wire as invalid JSON.
    /// </summary>
    private static async Task<int> ResearchCaptureAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--zone-id", "--input-file",
            "--title", "--source-url", "--source-author", "--source-date", "--text");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        var zoneId = options.Required("--zone-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId) || !ServiceSettingsLoader.IsSafeIdentifier(zoneId))
        {
            return Usage();
        }

        DateTimeOffset? capturedAt = null;
        if (options.Optional("--source-date") is { } dateText)
        {
            if (!DateTimeOffset.TryParse(dateText, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsedDate) ||
                parsedDate.Offset != TimeSpan.Zero)
            {
                return Usage();
            }

            capturedAt = parsedDate;
        }

        var text = await ReadResearchTextAsync(options).ConfigureAwait(false);
        if (text is null)
        {
            return Usage();
        }

        try
        {
            if (text.Length is <= 0 or > 1024 * 1024)
            {
                Console.Error.WriteLine("ERROR invalid_research_size");
                return 4;
            }

            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.ResearchCaptureOperation,
                    resourceId, zoneId, ContentBase64: Convert.ToBase64String(text),
                    SourceTitle: options.Optional("--title"),
                    SourceLocator: options.Optional("--source-url"),
                    SourceAuthor: options.Optional("--source-author"),
                    SourceCapturedAtUtc: capturedAt)).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "research_captured"))
            {
                WriteServiceError(result);
                return 4;
            }

            var revision = result.Reply.TryGetProperty("resourceRevision", out var value) ? value.GetInt64() : 0;
            PrintRegisteredSource(result.Reply);
            Console.WriteLine($"RESEARCH captured id={resourceId} revision={revision} textBytes={text.Length}");
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(text);
        }
    }

    private static async Task<byte[]?> ReadResearchTextAsync(CommandOptions options)
    {
        var inputPath = options.Optional("--input-file");
        var inline = options.Optional("--text");
        if (inputPath is not null && inline is not null)
        {
            return null;
        }

        if (inline is not null)
        {
            if (inline.Length == 0 || inline.Length > 1024 * 1024)
            {
                return null;
            }

            try
            {
                return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetBytes(inline);
            }
            catch (EncoderFallbackException)
            {
                return null;
            }
        }

        if (inputPath is null)
        {
            return null;
        }

        try
        {
            return await File.ReadAllBytesAsync(inputPath).ConfigureAwait(false);
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>
    /// S3-T4 research read: returns the exact captured text. With
    /// --output-file the bytes are written to that file (create-only) and the
    /// metadata is printed; without it the exact bytes stream on stdout like
    /// the owner resource read. Errors stay on stderr with a failing exit.
    /// </summary>
    private static async Task<int> ResearchReadAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--resource-revision", "--output-file");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId))
        {
            return Usage();
        }

        long? revision = null;
        if (options.Optional("--resource-revision") is { } revisionText)
        {
            if (!long.TryParse(revisionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed < 1)
            {
                return Usage();
            }

            revision = parsed;
        }

        var outputFile = options.Optional("--output-file");
        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.ResearchReadOperation,
                ResourceId: resourceId, ResourceRevision: revision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "research_note") ||
            !result.Reply.TryGetProperty("contentBase64", out var content) ||
            content.ValueKind != JsonValueKind.String)
        {
            WriteServiceError(result);
            return 4;
        }

        var text = Convert.FromBase64String(content.GetString() ?? string.Empty);
        try
        {
            if (outputFile is null)
            {
                var output = Console.OpenStandardOutput();
                await output.WriteAsync(text).ConfigureAwait(false);
                await output.FlushAsync().ConfigureAwait(false);
            }
            else
            {
                await using var output = new FileStream(outputFile, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                await output.WriteAsync(text).ConfigureAwait(false);
                await output.FlushAsync().ConfigureAwait(false);
                PrintRegisteredSource(result.Reply);
                Console.WriteLine($"RESEARCH text id={resourceId} revision={JsonValueText(result.Reply, "resourceRevision")} bytes={text.Length}");
            }

            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(text);
        }
    }

    private const int MaximumSourceEnrollmentRequestBytes = 8 * 1024;

    /// <summary>
    /// Reads the enrollment request file. The private locator travels in a
    /// file, never in command arguments, and is never echoed: the enrollment
    /// reply names the mapping without the locator.
    /// </summary>
    private static async Task<string> ReadSourceEnrollmentLocatorAsync(string path)
    {
        var content = await File.ReadAllBytesAsync(path).ConfigureAwait(false);
        try
        {
            if (content.Length is <= 0 or > MaximumSourceEnrollmentRequestBytes)
            {
                throw new ArgumentException("The source enrollment request file is invalid.");
            }

            return ParseSourceEnrollmentLocator(content);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }

    private static string ParseSourceEnrollmentLocator(byte[] content)
    {
        string? locator;
        try
        {
            using var document = JsonDocument.Parse(content);
            locator = document.RootElement.TryGetProperty("locator", out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("The source enrollment request file is invalid.", ex);
        }

        if (string.IsNullOrWhiteSpace(locator) || locator.Any(char.IsControl) || locator.Length > 4096)
        {
            throw new ArgumentException("The source enrollment request file is invalid.");
        }

        return locator;
    }

    private static async Task<int> SourceEnrollAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--source-id", "--zone-id", "--format", "--format-version", "--input-file");
        var controlPipe = ControlPipe(options);
        var sourceId = options.Required("--source-id");
        var zoneId = options.Required("--zone-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(sourceId) || !ServiceSettingsLoader.IsSafeIdentifier(zoneId))
        {
            return Usage();
        }

        var format = options.Required("--format");
        if (!long.TryParse(options.Required("--format-version"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var formatVersion) ||
            formatVersion is < 1 or > 1_000_000)
        {
            return Usage();
        }

        var locator = await ReadSourceEnrollmentLocatorAsync(options.Required("--input-file")).ConfigureAwait(false);
        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.SourceEnrollOperation,
                ResourceId: sourceId, ZoneId: zoneId, SourceLocator: locator, SourceFormat: format,
                SourceFormatVersion: (int)formatVersion)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "source_enrolled"))
        {
            WriteServiceError(result);
            return 4;
        }

        PrintSourceEnrollment(result.Reply);
        return 0;
    }
    private static async Task<int> SourceFolderEnrollAsync(CommandOptions options)
    {
        options.RequireOnly(
            "--control-pipe", "--folder", "--zone-id", "--format", "--format-version",
            "--recursive", "--include-globs", "--exclude-globs", "--raw-preservation-until-utc");
        var controlPipe = ControlPipe(options);
        var root = options.Required("--folder");
        var zoneId = options.Required("--zone-id");
        var format = options.Required("--format");
        if (!SourceEnrollmentGrammar.IsLocator(root) ||
            !ServiceSettingsLoader.IsSafeIdentifier(zoneId) ||
            !SourceEnrollmentGrammar.IsFormat(format) ||
            !int.TryParse(options.Required("--format-version"), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var formatVersion) ||
            formatVersion is < 1 or > 1_000_000 ||
            !bool.TryParse(options.Required("--recursive"), out var recursive))
        {
            return Usage();
        }
        DateTimeOffset? rawPreservationRetainUntilUtc = null;
        if (options.Optional("--raw-preservation-until-utc") is { } retainUntilText)
        {
            if (!TryParseExplicitUtc(retainUntilText, out var retainUntil) || retainUntil <= DateTimeOffset.UtcNow)
            {
                return Usage();
            }

            rawPreservationRetainUntilUtc = retainUntil;
        }

        string[] includePatterns;
        string[] excludePatterns;
        try
        {
            includePatterns = ParseFolderPatterns(options.Required("--include-globs"), allowNone: false);
            excludePatterns = ParseFolderPatterns(options.Required("--exclude-globs"), allowNone: true);
            includePatterns = SourceFolderEnrollmentGrammar.NormalizePatterns(includePatterns, required: true);
            excludePatterns = SourceFolderEnrollmentGrammar.NormalizePatterns(excludePatterns, required: false);
        }
        catch (ArgumentException)
        {
            return Usage();
        }

        var previewResult = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.SourceFolderPreviewOperation,
                ZoneId: zoneId,
                SourceFormat: format,
                SourceFormatVersion: formatVersion,
                SourceFolderRoot: root,
                SourceFolderRecursive: recursive,
                SourceFolderIncludePatterns: includePatterns,
                SourceFolderExcludePatterns: excludePatterns,
                SourceFolderRawPreservationRetainUntilUtc: rawPreservationRetainUntilUtc)).ConfigureAwait(false);
        if (!previewResult.Success || !HasStatus(previewResult.Reply, "source_folder_previewed") ||
            !previewResult.Reply.TryGetProperty("sourceFolderPreview", out var preview) ||
            preview.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(previewResult);
            return 4;
        }

        PrintSourceFolderPreview(preview);
        Console.Write("Type ENROLL to enroll exactly these files; any other input cancels: ");
        if (!string.Equals(Console.ReadLine(), "ENROLL", StringComparison.Ordinal))
        {
            Console.WriteLine("CANCELLED; folder membership unchanged");
            return 0;
        }

        var previewId = JsonValueText(preview, "previewId");
        var enrollmentResult = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.SourceFolderEnrollOperation,
                SourceFolderPreviewId: previewId,
                SourceFolderConfirmation: "ENROLL")).ConfigureAwait(false);
        var alreadyEnrolled = HasStatus(enrollmentResult.Reply, "source_folder_already_enrolled");
        var enrolledNow = HasStatus(enrollmentResult.Reply, "source_folder_enrolled");
        if (!enrollmentResult.Success || (!alreadyEnrolled && !enrolledNow))
        {
            WriteServiceError(enrollmentResult);
            return 4;
        }

        if (!enrollmentResult.Reply.TryGetProperty("sourceFolderEnrollment", out var enrollment) ||
            enrollment.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(enrollmentResult);
            return 4;
        }

        Console.WriteLine(
            $"SOURCE FOLDER {(alreadyEnrolled ? "already_enrolled" : "enrolled")} id={JsonValueText(enrollment, "folderId")} " +
            $"members={JsonValueText(enrollment, "memberCount")} format={JsonValueText(enrollment, "format")} " +
            $"recursive={JsonFlagText(enrollment, "recursive")} " +
            $"rawPreservationRetainUntilUtc={JsonValueText(enrollment, "rawPreservationRetainUntilUtc")} " +
            $"refreshOptIn={JsonFlagText(enrollment, "refreshOptIn")}");
        return 0;
    }

    private static async Task<int> SourceFolderRefreshOptInAsync(CommandOptions options, bool optIn)
    {
        options.RequireOnly("--control-pipe", "--folder-id");
        var controlPipe = ControlPipe(options);
        var folderId = options.Required("--folder-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(folderId))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(
            controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                optIn
                    ? ServiceRequestHandler.SourceFolderRefreshOptInOperation
                    : ServiceRequestHandler.SourceFolderRefreshOptOutOperation,
                ResourceId: folderId)).ConfigureAwait(false);
        var expected = optIn ? "source_folder_refresh_opted_in" : "source_folder_refresh_opted_out";
        if (!result.Success || !HasStatus(result.Reply, expected) ||
            !result.Reply.TryGetProperty("sourceFolderEnrollment", out var enrollment) ||
            enrollment.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 4;
        }

        Console.WriteLine(
            $"SOURCE FOLDER {(optIn ? "refresh_opted_in" : "refresh_opted_out")} " +
            $"id={JsonValueText(enrollment, "folderId")} " +
            $"refreshOptIn={JsonFlagText(enrollment, "refreshOptIn")} " +
            $"members={JsonValueText(enrollment, "memberCount")}");
        return 0;
    }

    private static string[] ParseFolderPatterns(string value, bool allowNone)
    {
        if (allowNone && string.Equals(value.Trim(), "none", StringComparison.OrdinalIgnoreCase))
        {
            return Array.Empty<string>();
        }

        var patterns = value.Split(',', StringSplitOptions.TrimEntries);
        if (patterns.Length == 0 || patterns.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("Folder glob patterns must be comma-separated and non-empty.");
        }

        return patterns;
    }

    private static void PrintSourceFolderPreview(JsonElement preview)
    {
        var rawRetentionSelected = preview.TryGetProperty("rawPreservationRetainUntilUtc", out var rawRetention) &&
            rawRetention.ValueKind == JsonValueKind.String;
        var rawRetentionText = rawRetentionSelected ? rawRetention.GetString()! : "none";
        Console.WriteLine(
            $"SOURCE FOLDER PREVIEW root={JsonSerializer.Serialize(JsonValueText(preview, "rootLocator"))} " +
            $"zone={JsonValueText(preview, "zoneId")} format={JsonValueText(preview, "format")} " +
            $"version={JsonValueText(preview, "formatVersion")} recursive={JsonFlagText(preview, "recursive")} " +
            $"rawPreservation={(rawRetentionSelected ? "opt_in" : "reference_only")} " +
            $"retainUntilUtc={rawRetentionText}");
        var entries = preview.GetProperty("entries");
        var includedCount = 0;
        foreach (var entry in entries.EnumerateArray())
        {
            var relativePath = JsonValueText(entry, "relativePath");
            var included = JsonFlagText(entry, "included") == "true";
            if (included)
            {
                includedCount++;
            }

            var reason = JsonValueText(entry, "exclusionReason");
            Console.WriteLine(
                $"FOLDER ENTRY path={JsonSerializer.Serialize(relativePath)} " +
                $"included={(included ? "true" : "false")}" +
                (included ? string.Empty : $" reason={reason}"));
        }

        Console.WriteLine($"FOLDER PREVIEW entries={entries.GetArrayLength()} included={includedCount}");
    }



    /// <summary>
    /// The owner names one candidate path through a private request file.
    /// The service adopts it only if its whole-file length and digest match
    /// the enrolled generation; no alternate path is searched or followed.
    /// </summary>
    private static async Task<int> SourceRelocateAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--source-id", "--source-generation", "--input-file");
        var controlPipe = ControlPipe(options);
        var sourceId = options.Required("--source-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(sourceId) ||
            !long.TryParse(options.Required("--source-generation"), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var generation) || generation < 1)
        {
            return Usage();
        }

        var locator = await ReadSourceEnrollmentLocatorAsync(options.Required("--input-file")).ConfigureAwait(false);
        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.SourceRelocateOperation,
                ResourceId: sourceId, SourceLocator: locator, SourceGeneration: generation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "source_relocated"))
        {
            WriteServiceError(result);
            return 4;
        }

        PrintSourceEnrollment(result.Reply);
        return 0;
    }

    private static async Task<int> SourceRevokeAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--source-id");
        var controlPipe = ControlPipe(options);
        var sourceId = options.Required("--source-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(sourceId))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.SourceRevokeOperation,
                ResourceId: sourceId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "source_revoked"))
        {
            WriteServiceError(result);
            return 4;
        }

        PrintSourceEnrollment(result.Reply);
        return 0;
    }

    private static async Task<int> SourceStatusAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--source-id");
        var controlPipe = ControlPipe(options);
        var sourceId = options.Required("--source-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(sourceId))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.SourceStatusOperation,
                ResourceId: sourceId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "source_status"))
        {
            WriteServiceError(result);
            return 3;
        }

        PrintSourceEnrollment(result.Reply);
        PrintSourceIngestion(result.Reply);
        return 0;
    }

    private static async Task<int> SourceIngestAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--source-id");
        var controlPipe = ControlPipe(options);
        var sourceId = options.Required("--source-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(sourceId))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.SourceIngestOperation,
                ResourceId: sourceId)).ConfigureAwait(false);
        if (!result.Success || !HasIngestResult(result.Reply))
        {
            WriteServiceError(result);
            return 4;
        }

        Console.WriteLine($"SOURCE INGEST status={JsonValueText(result.Reply, "status")}");
        PrintSourceEnrollment(result.Reply);
        PrintSourceIngestion(result.Reply);
        return 0;
    }

    /// <summary>
    /// S3-T6 owner ingestion pause: an explicit per-source stop. The reply
    /// carries the paused life state; no transcript is opened and no
    /// checkpoint moves.
    /// </summary>
    private static async Task<int> SourcePauseAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--source-id");
        var controlPipe = ControlPipe(options);
        var sourceId = options.Required("--source-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(sourceId))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.SourcePauseOperation,
                ResourceId: sourceId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "source_paused"))
        {
            WriteServiceError(result);
            return 4;
        }

        PrintSourceEnrollment(result.Reply);
        return 0;
    }

    /// <summary>
    /// S3-T6 owner ingestion resume: clears an explicit pause and reports the
    /// persisted checkpoint the next ingest continues from. Resume after
    /// unlock never duplicates already accepted events.
    /// </summary>
    private static async Task<int> SourceResumeAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--source-id");
        var controlPipe = ControlPipe(options);
        var sourceId = options.Required("--source-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(sourceId))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.SourceResumeOperation,
                ResourceId: sourceId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "source_resumed"))
        {
            WriteServiceError(result);
            return 4;
        }

        PrintSourceEnrollment(result.Reply);
        PrintSourceIngestion(result.Reply);
        return 0;
    }

    /// <summary>
    /// S3-T6 safe refresh opt-in/opt-out: one explicit owner consent flag per
    /// source. Refresh runs only for opted-in sources while unlocked; the
    /// reply names the updated consent beside the persisted checkpoint.
    /// </summary>
    private static async Task<int> SourceRefreshOptInAsync(CommandOptions options, bool optIn)
    {
        options.RequireOnly("--control-pipe", "--source-id");
        var controlPipe = ControlPipe(options);
        var sourceId = options.Required("--source-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(sourceId))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                optIn ? ServiceRequestHandler.SourceRefreshOptInOperation : ServiceRequestHandler.SourceRefreshOptOutOperation,
                ResourceId: sourceId)).ConfigureAwait(false);
        var expected = optIn ? "source_refresh_opted_in" : "source_refresh_opted_out";
        if (!result.Success || !HasStatus(result.Reply, expected))
        {
            WriteServiceError(result);
            return 4;
        }

        PrintSourceEnrollment(result.Reply);
        PrintSourceIngestion(result.Reply);
        return 0;
    }

    private static async Task<int> SourceRawPreservationOptInAsync(CommandOptions options, bool optIn)
    {
        if (optIn)
        {
            options.RequireOnly("--control-pipe", "--source-id", "--retain-until-utc");
        }
        else
        {
            options.RequireOnly("--control-pipe", "--source-id");
        }

        var controlPipe = ControlPipe(options);
        var sourceId = options.Required("--source-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(sourceId))
        {
            return Usage();
        }

        DateTimeOffset? retainUntilUtc = null;
        if (optIn)
        {
            if (!TryParseExplicitUtc(options.Required("--retain-until-utc"), out var retainUntil) ||
                retainUntil <= DateTimeOffset.UtcNow)
            {
                return Usage();
            }

            retainUntilUtc = retainUntil;
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                optIn
                    ? ServiceRequestHandler.SourceRawPreservationOptInOperation
                    : ServiceRequestHandler.SourceRawPreservationOptOutOperation,
                ResourceId: sourceId,
                RawPreservationRetainUntilUtc: retainUntilUtc)).ConfigureAwait(false);
        var expected = optIn ? "source_raw_preservation_opted_in" : "source_raw_preservation_opted_out";
        if (!result.Success || !HasStatus(result.Reply, expected))
        {
            WriteServiceError(result);
            return 4;
        }

        PrintSourceEnrollment(result.Reply);
        PrintSourceIngestion(result.Reply);
        return 0;
    }

    private static async Task<int> SourcePreservedRecordReadAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--source-id", "--offset", "--output-file");
        var controlPipe = ControlPipe(options);
        var sourceId = options.Required("--source-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(sourceId) ||
            !long.TryParse(options.Required("--offset"), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var offset) || offset < 0)
        {
            return Usage();
        }

        var outputFile = options.Required("--output-file");
        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.SourcePreservedRecordReadOperation,
                ResourceId: sourceId,
                SourceRecordOffset: offset)).ConfigureAwait(false);
        var hasServiceError = result.Reply.ValueKind == JsonValueKind.Object &&
            ((result.Reply.TryGetProperty("error", out var serviceError) &&
              serviceError.ValueKind == JsonValueKind.String) ||
             (result.Reply.TryGetProperty("errorCode", out var serviceErrorCode) &&
              serviceErrorCode.ValueKind == JsonValueKind.String));
        if (!result.Success || hasServiceError)
        {
            WriteServiceError(result);
            return 4;
        }

        if (!HasStatus(result.Reply, "source_preserved_record") ||
            !result.Reply.TryGetProperty("sourcePreservedRecord", out var record) ||
            record.ValueKind != JsonValueKind.Object ||
            !record.TryGetProperty("sourceId", out var returnedSourceId) ||
            returnedSourceId.ValueKind != JsonValueKind.String ||
            !string.Equals(returnedSourceId.GetString(), sourceId, StringComparison.Ordinal) ||
            !record.TryGetProperty("offset", out var returnedOffset) ||
            !returnedOffset.TryGetInt64(out var actualOffset) || actualOffset != offset ||
            !record.TryGetProperty("length", out var returnedLength) ||
            !returnedLength.TryGetInt32(out var length) || length <= 0 ||
            !record.TryGetProperty("digest", out var returnedDigest) ||
            returnedDigest.ValueKind != JsonValueKind.String ||
            !record.TryGetProperty("retainUntilUtc", out var returnedRetention) ||
            !returnedRetention.TryGetDateTimeOffset(out var retainUntilUtc) ||
            retainUntilUtc.Offset != TimeSpan.Zero ||
            !record.TryGetProperty("contentBase64", out var returnedContent) ||
            returnedContent.ValueKind != JsonValueKind.String)
        {
            Console.Error.WriteLine("ERROR source_preserved_record_invalid");
            return 4;
        }


        byte[] content;
        try
        {
            content = Convert.FromBase64String(returnedContent.GetString()!);
        }
        catch (FormatException)
        {
            Console.Error.WriteLine("ERROR source_preserved_record_invalid");
            return 4;
        }

        try
        {
            var digest = returnedDigest.GetString();
            if (content.Length != length || !SourceFingerprint.Matches(digest, content))
            {
                Console.Error.WriteLine("ERROR source_preserved_record_invalid");
                return 4;
            }

            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(outputFile);
            }
            catch (ArgumentException)
            {
                return Usage();
            }

            var created = false;
            try
            {
                await using (var output = new FileStream(
                    fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.None))
                {
                    created = true;
                    await output.WriteAsync(content).ConfigureAwait(false);
                    await output.FlushAsync().ConfigureAwait(false);
                }
            }
            catch (Exception exportFailure) when (exportFailure is IOException or UnauthorizedAccessException)
            {
                if (created)
                {
                    try
                    {
                        File.Delete(fullPath);
                    }
                    catch (Exception cleanupFailure) when (cleanupFailure is IOException or UnauthorizedAccessException)
                    {
                        Console.Error.WriteLine("ERROR source_preserved_record_export_cleanup_failed");
                        return 4;
                    }
                }

                Console.Error.WriteLine("ERROR source_preserved_record_export_failed");
                return 4;
            }

            Console.WriteLine(
                $"PRESERVED SOURCE RECORD id={sourceId} offset={offset} bytes={length} " +
                $"digest={digest} retainUntilUtc={retainUntilUtc:O} exportedFile={JsonSerializer.Serialize(fullPath)}");
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }

    /// <summary>
    /// S3-T6 owner allowlist listing: every enrolled source with its life,
    /// checkpoint and refresh consent. Listing never opens a transcript.
    /// </summary>
    private static async Task<int> SourceListAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.SourceListOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "sources_listed") ||
            !result.Reply.TryGetProperty("sourceEnrollments", out var enrollments) ||
            enrollments.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 3;
        }

        foreach (var enrollment in enrollments.EnumerateArray())
        {
            Console.WriteLine($"SOURCE id={JsonValueText(enrollment, "sourceId")} zone={JsonValueText(enrollment, "zoneId")} format={JsonValueText(enrollment, "format")} version={JsonValueText(enrollment, "formatVersion")} generation={JsonValueText(enrollment, "generation")} life={JsonValueText(enrollment, "life")} availability={JsonValueText(enrollment, "availability")} pausedUtc={JsonValueText(enrollment, "pausedAtUtc")} refreshOptIn={JsonFlagText(enrollment, "refreshOptIn")} refreshOptOut={JsonFlagText(enrollment, "refreshOptOut")} folderId={JsonValueText(enrollment, "folderId")} folderRefreshOptIn={JsonFlagText(enrollment, "folderRefreshOptIn")} sourceReferenceRevision={JsonValueText(enrollment, "sourceReferenceRevision")} journalCiphertextBytes={JsonValueText(enrollment, "journalCiphertextBytes")} snapshotCiphertextBytes={JsonValueText(enrollment, "snapshotCiphertextBytes")} snapshotRevision={JsonValueText(enrollment, "snapshotRevision")}");
        }

        Console.WriteLine($"SOURCES count={enrollments.GetArrayLength()}");
        return 0;
    }

    /// <summary>
    /// S3-T6-A2 owner refresh: one explicit idempotent pass over the owner
    /// allowlist plus the continuous owner-opt-in background loop. Only opted-in,
    /// active sources are ingested from their persisted checkpoints; every skipped
    /// source names its reason with no read. The background loop runs the same pass
    /// periodically while unlocked without a manual command; lock/pause/disable
    /// stop the in-flight pass at its next per-source boundary, and unlock/restart
    /// resume from persisted checkpoints without duplicates.
    /// </summary>
    private static async Task<int> SourceRefreshAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.SourceRefreshOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "sources_refreshed") ||
            !result.Reply.TryGetProperty("sourceRefresh", out var entries) ||
            entries.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 4;
        }

        foreach (var entry in entries.EnumerateArray())
        {
            Console.WriteLine($"REFRESH source={JsonValueText(entry, "sourceId")} status={JsonValueText(entry, "status")} consumedOffset={JsonValueText(entry, "consumedOffset")} eventsAdded={JsonValueText(entry, "eventsAdded")} diagnosticsAdded={JsonValueText(entry, "diagnosticsAdded")} diagnostic={JsonValueText(entry, "diagnosticCode")}");
        }

        Console.WriteLine($"REFRESH count={entries.GetArrayLength()}");
        return 0;
    }
    /// <summary>
    /// S5-T7 owner mapping review submission: holds one source whose
    /// zone/format mapping is unresolved in the private quarantine. The
    /// private locator travels in a request file, never in arguments; the
    /// reply names the held mapping without echoing the locator. No zone is
    /// ever defaulted and no transcript is ever opened by this command.
    /// </summary>
    private static async Task<int> SourceMappingSubmitAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--source-id", "--input-file", "--zone-id", "--format", "--format-version");
        var controlPipe = ControlPipe(options);
        var sourceId = options.Required("--source-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(sourceId))
        {
            return Usage();
        }

        var zoneId = options.Optional("--zone-id");
        var format = options.Optional("--format");
        int? formatVersion = null;
        if (options.Optional("--format-version") is { } formatVersionText)
        {
            if (!long.TryParse(formatVersionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ||
                parsed is < 1 or > 1_000_000)
            {
                return Usage();
            }

            formatVersion = (int)parsed;
        }

        if ((zoneId is not null && !ServiceSettingsLoader.IsSafeIdentifier(zoneId)) ||
            (formatVersion is not null && format is null))
        {
            return Usage();
        }

        var locator = await ReadSourceEnrollmentLocatorAsync(options.Required("--input-file")).ConfigureAwait(false);
        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.SourceMappingSubmitOperation,
                ResourceId: sourceId, ZoneId: zoneId, SourceLocator: locator,
                SourceFormat: format, SourceFormatVersion: formatVersion)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "source_mapping_held"))
        {
            WriteServiceError(result);
            return 4;
        }

        PrintSourceEnrollment(result.Reply);
        return 0;
    }

    /// <summary>
    /// S5-T7 mapping resolution withdrawal: clears one held mapping-unknown
    /// submission without enrolling it. The held locator is never opened.
    /// </summary>
    private static async Task<int> SourceMappingResolveAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--source-id");
        var controlPipe = ControlPipe(options);
        var sourceId = options.Required("--source-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(sourceId))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.SourceMappingResolveOperation,
                ResourceId: sourceId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "source_mapping_withdrawn"))
        {
            WriteServiceError(result);
            return 4;
        }

        Console.WriteLine($"SOURCE MAPPING withdrawn id={sourceId}");
        return 0;
    }


    private static async Task<int> SourceSnapshotListAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--source-id");
        var controlPipe = ControlPipe(options);
        var sourceId = options.Required("--source-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(sourceId))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.SourceSnapshotListOperation, ResourceId: sourceId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "source_snapshots"))
        {
            WriteServiceError(result);
            return 3;
        }

        var snapshots = result.Reply.TryGetProperty("sourceSnapshots", out var values) &&
            values.ValueKind == JsonValueKind.Array
                ? values.EnumerateArray().ToArray()
                : Array.Empty<JsonElement>();
        foreach (var snapshot in snapshots)
        {
            Console.WriteLine($"SOURCE SNAPSHOT id={JsonValueText(snapshot, "id")} zone={JsonValueText(snapshot, "zoneId")} revision={JsonValueText(snapshot, "revision")} generation={JsonValueText(snapshot, "generation")}");
        }

        Console.WriteLine($"SOURCE SNAPSHOTS source={sourceId} count={snapshots.Length}");
        return 0;
    }

    private static async Task<int> SourceSnapshotPreserveAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--source-id", "--source-revision", "--retain-until-utc");
        var controlPipe = ControlPipe(options);
        var sourceId = options.Required("--source-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(sourceId) ||
            !long.TryParse(options.Required("--source-revision"), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var sourceRevision) || sourceRevision < 1 ||
            !TryParseExplicitUtc(options.Required("--retain-until-utc"), out var retainUntilUtc))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.SourceSnapshotPreserveOperation,
                ResourceId: sourceId,
                ResourceRevision: sourceRevision,
                SnapshotRetainUntilUtc: retainUntilUtc)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "source_snapshot_preserved"))
        {
            WriteServiceError(result);
            return 4;
        }

        PrintSourceSnapshot(result.Reply);
        return 0;
    }

    /// <summary>
    /// Snapshot content leaves the service only when the owner names an
    /// explicit export file. No default stdout body or temporary plaintext
    /// file is created.
    /// </summary>
    private static async Task<int> SourceSnapshotReadAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--snapshot-id", "--snapshot-revision", "--output-file");
        var controlPipe = ControlPipe(options);
        var snapshotId = options.Required("--snapshot-id");
        var outputFile = options.Required("--output-file");
        if (!SourceSnapshotIds.IsSnapshotId(snapshotId) ||
            !long.TryParse(options.Required("--snapshot-revision"), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var revision) || revision < 1)
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.SourceSnapshotReadOperation,
                ResourceId: snapshotId, ResourceRevision: revision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "source_snapshot") ||
            !result.Reply.TryGetProperty("sourceSnapshot", out var snapshot) ||
            !snapshot.TryGetProperty("contentBase64", out var content) ||
            content.ValueKind != JsonValueKind.String)
        {
            WriteServiceError(result);
            return 4;
        }

        var bytes = Convert.FromBase64String(content.GetString() ?? string.Empty);
        try
        {
            await using var output = new FileStream(outputFile, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await output.WriteAsync(bytes).ConfigureAwait(false);
            await output.FlushAsync().ConfigureAwait(false);
            PrintSourceSnapshot(result.Reply);
            Console.WriteLine($"SOURCE SNAPSHOT exported id={snapshotId} revision={revision} bytes={bytes.Length}");
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private static async Task<int> SourceSnapshotRetainAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--snapshot-id", "--expected-revision", "--retain-until-utc");
        var controlPipe = ControlPipe(options);
        var snapshotId = options.Required("--snapshot-id");
        if (!SourceSnapshotIds.IsSnapshotId(snapshotId) ||
            !long.TryParse(options.Required("--expected-revision"), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var expectedRevision) || expectedRevision < 1 ||
            !TryParseExplicitUtc(options.Required("--retain-until-utc"), out var retainUntilUtc))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.SourceSnapshotRetainOperation,
                ResourceId: snapshotId,
                ResourceRevision: expectedRevision,
                SnapshotRetainUntilUtc: retainUntilUtc)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "source_snapshot_retained"))
        {
            WriteServiceError(result);
            return 4;
        }

        PrintSourceSnapshot(result.Reply);
        return 0;
    }

    private static async Task<int> SourceSnapshotPurgeAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--snapshot-id", "--expected-revision");
        var controlPipe = ControlPipe(options);
        var snapshotId = options.Required("--snapshot-id");
        if (!SourceSnapshotIds.IsSnapshotId(snapshotId) ||
            !long.TryParse(options.Required("--expected-revision"), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var expectedRevision) || expectedRevision < 1)
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.SourceSnapshotPurgeOperation,
                ResourceId: snapshotId, ResourceRevision: expectedRevision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "source_snapshot_purged"))
        {
            WriteServiceError(result);
            return 4;
        }

        PrintSourceSnapshot(result.Reply);
        return 0;
    }

    private static bool TryParseExplicitUtc(string value, out DateTimeOffset timestamp)
    {
        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out timestamp) &&
            timestamp.Offset == TimeSpan.Zero &&
            (value.EndsWith('Z') || value.EndsWith("+00:00", StringComparison.Ordinal)))
        {
            return true;
        }

        timestamp = default;
        return false;
    }

    private static void PrintSourceSnapshot(JsonElement reply)
    {
        if (!reply.TryGetProperty("sourceSnapshot", out var snapshot) ||
            snapshot.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        Console.WriteLine($"SOURCE SNAPSHOT id={JsonValueText(snapshot, "id")} zone={JsonValueText(snapshot, "zoneId")} revision={JsonValueText(snapshot, "revision")} source={JsonValueText(snapshot, "sourceId")} sourceRevision={JsonValueText(snapshot, "sourceRevision")} generation={JsonValueText(snapshot, "sourceGeneration")} bytes={JsonValueText(snapshot, "sourceLength")} digest={JsonValueText(snapshot, "sourceDigest")} capturedUtc={JsonValueText(snapshot, "capturedAtUtc")} retainUntilUtc={JsonValueText(snapshot, "retainUntilUtc")} purged={JsonValueText(snapshot, "purged")}");
    }

    /// <summary>
    /// A successful ingest reply carries a status; every refusal (not
    /// enrolled, revoked, quarantined, generation change, unreadable, limits)
    /// is an error reply and must surface as a failing command.
    /// </summary>
    private static bool HasIngestResult(JsonElement reply) =>
        reply.ValueKind == JsonValueKind.Object &&
        reply.TryGetProperty("status", out var status) &&
        status.ValueKind == JsonValueKind.String &&
        !string.IsNullOrEmpty(status.GetString()) &&
        !(reply.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.String);

    private static void PrintSourceEnrollment(JsonElement reply)
    {
        if (!reply.TryGetProperty("sourceEnrollment", out var enrollment) || enrollment.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        Console.WriteLine(
            $"SOURCE id={JsonValueText(enrollment, "sourceId")} zone={JsonValueText(enrollment, "zoneId")} " +
            $"format={JsonValueText(enrollment, "format")} version={JsonValueText(enrollment, "formatVersion")} " +
            $"generation={JsonValueText(enrollment, "generation")} life={JsonValueText(enrollment, "life")} " +
            $"availability={JsonValueText(enrollment, "availability")} " +
            $"observedUtc={JsonValueText(enrollment, "availabilityObservedAtUtc")} " +
            $"sourceReferenceRevision={JsonValueText(enrollment, "sourceReferenceRevision")} " +
            $"anchorLength={JsonValueText(enrollment, "anchorLength")} " +
            $"enrolledUtc={JsonValueText(enrollment, "enrolledAtUtc")} " +
            $"relocatedUtc={JsonValueText(enrollment, "relocatedAtUtc")} " +
            $"pausedUtc={JsonValueText(enrollment, "pausedAtUtc")} " +
            $"refreshOptIn={JsonFlagText(enrollment, "refreshOptIn")} " +
            $"refreshOptOut={JsonFlagText(enrollment, "refreshOptOut")} " +
            $"folderId={JsonValueText(enrollment, "folderId")} " +
            $"folderRefreshOptIn={JsonFlagText(enrollment, "folderRefreshOptIn")} " +
            $"rawPreservationOptIn={JsonFlagText(enrollment, "rawPreservationOptIn")} " +
            $"rawPreservationRetainUntilUtc={JsonValueText(enrollment, "rawPreservationRetainUntilUtc")} " +
            $"journalCiphertextBytes={JsonValueText(enrollment, "journalCiphertextBytes")} " +
            $"snapshotCiphertextBytes={JsonValueText(enrollment, "snapshotCiphertextBytes")} " +
            $"snapshotRevision={JsonValueText(enrollment, "snapshotRevision")}");
        Console.WriteLine(
            $"SOURCE FACETS availability={JsonValueText(enrollment, "availability")} " +
            $"preservation={JsonValueText(enrollment, "preservation")} " +
            $"interpretation={JsonValueText(enrollment, "interpretation")} " +
            $"derivation={JsonValueText(enrollment, "derivation")} " +
            $"pendingTailBytes={JsonValueText(enrollment, "pendingTailBytes")} " +
            $"preservedBytes={JsonValueText(enrollment, "preservedBytes")} " +
            $"uninterpretedRecords={JsonValueText(enrollment, "uninterpretedRecords")} " +
            $"unprocessedBytes={JsonValueText(enrollment, "unprocessedBytes")} " +
            $"preservedPendingBytes={JsonValueText(enrollment, "preservedPendingBytes")}");
        if (string.Equals(JsonValueText(enrollment, "preservation"), "reference_only", StringComparison.Ordinal))
        {
            Console.WriteLine("SOURCE BYTES source_dependent=true; exact original bytes are not stored in the vault.");
        }

        if (enrollment.TryGetProperty("lastDiagnostic", out var diagnostic) &&
            diagnostic.ValueKind == JsonValueKind.Object)
        {
            Console.WriteLine(
                $"SOURCE DIAGNOSTIC code={JsonValueText(diagnostic, "code")} " +
                $"offset={JsonValueText(diagnostic, "offset")}");
        }

        if (enrollment.TryGetProperty("preservedRecords", out var records) &&
            records.ValueKind == JsonValueKind.Array)
        {
            foreach (var record in records.EnumerateArray())
            {
                Console.WriteLine(
                    $"PRESERVED SOURCE RECORD offset={JsonValueText(record, "offset")} " +
                    $"length={JsonValueText(record, "length")} digest={JsonValueText(record, "digest")} " +
                    $"retainUntilUtc={JsonValueText(record, "retainUntilUtc")}");
            }
        }

        if (enrollment.TryGetProperty("quarantine", out var quarantine) && quarantine.ValueKind == JsonValueKind.Object)
        {
            Console.WriteLine($"quarantine={JsonValueText(quarantine, "reason")} detail={JsonValueText(quarantine, "detail")} recordedUtc={JsonValueText(quarantine, "recordedAtUtc")}");
        }
    }

    private static void PrintSourceIngestion(JsonElement reply)
    {
        if (!reply.TryGetProperty("sourceIngestion", out var journal) || journal.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        Console.WriteLine($"checkpoint consumedOffset={JsonValueText(journal, "consumedOffset")} journalRevision={JsonValueText(journal, "journalRevision")} events={JsonValueText(journal, "eventCount")} diagnostics={JsonValueText(journal, "diagnosticCount")} lastIngestUtc={JsonValueText(journal, "lastIngestUtc")}");
    }
    private static async Task<int> RelationCreateAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--zone-id", "--input-file",
            "--kind", "--state", "--from", "--to", "--reason", "--state-reason", "--method");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        var zoneId = options.Required("--zone-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId) || !ServiceSettingsLoader.IsSafeIdentifier(zoneId))
        {
            return Usage();
        }

        var content = await ReadRelationDraftAsync(options).ConfigureAwait(false);
        if (content is null)
        {
            return Usage();
        }

        try
        {
            if (content.Length is <= 0 or > 1024 * 1024)
            {
                Console.Error.WriteLine("ERROR invalid_relation_size");
                return 4;
            }

            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.RelationCreateOperation,
                    resourceId, zoneId, ContentBase64: Convert.ToBase64String(content))).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "relation_created"))
            {
                WriteServiceError(result);
                return 4;
            }

            var revision = result.Reply.TryGetProperty("resourceRevision", out var value) ? value.GetInt64() : 0;
            PrintRelation(result.Reply);
            Console.WriteLine($"RELATION stored revision={revision}");
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }

    private static async Task<int> RelationTransitionAsync(CommandOptions options, string transitionCommand)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--expected-revision", "--input-file", "--reason");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId))
        {
            return Usage();
        }

        if (!long.TryParse(options.Required("--expected-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var expectedRevision) ||
            expectedRevision < 1)
        {
            return Usage();
        }

        var content = await ReadRelationTransitionAsync(options, transitionCommand).ConfigureAwait(false);
        if (content is { Length: <= 0 or > 1024 * 1024 })
        {
            Console.Error.WriteLine("ERROR invalid_relation_size");
            return 4;
        }

        try
        {
            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, transitionCommand,
                    ResourceId: resourceId,
                    ContentBase64: content is null ? null : Convert.ToBase64String(content),
                    ResourceRevision: expectedRevision)).ConfigureAwait(false);
            var expectedStatus = string.Equals(transitionCommand, ServiceRequestHandler.RelationAcceptOperation, StringComparison.Ordinal)
                ? "relation_accepted"
                : string.Equals(transitionCommand, ServiceRequestHandler.RelationRejectOperation, StringComparison.Ordinal)
                    ? "relation_rejected"
                    : string.Equals(transitionCommand, ServiceRequestHandler.RelationUnlinkOperation, StringComparison.Ordinal)
                        ? "relation_unlinked"
                        : "relation_relinked";
            if (!result.Success || !HasStatus(result.Reply, expectedStatus))
            {
                WriteServiceError(result);
                return 4;
            }

            var revision = result.Reply.TryGetProperty("resourceRevision", out var value) ? value.GetInt64() : 0;
            PrintRelation(result.Reply);
            Console.WriteLine($"RELATION stored revision={revision}");
            return 0;
        }
        finally
        {
            if (content is { Length: > 0 })
            {
                CryptographicOperations.ZeroMemory(content);
            }
        }
    }

    private static Task<int> RelationAcceptAsync(CommandOptions options) =>
        RelationTransitionAsync(options, ServiceRequestHandler.RelationAcceptOperation);

    private static Task<int> RelationRejectAsync(CommandOptions options) =>
        RelationTransitionAsync(options, ServiceRequestHandler.RelationRejectOperation);

    private static Task<int> RelationUnlinkAsync(CommandOptions options) =>
        RelationTransitionAsync(options, ServiceRequestHandler.RelationUnlinkOperation);

    private static Task<int> RelationRelinkAsync(CommandOptions options) =>
        RelationTransitionAsync(options, ServiceRequestHandler.RelationRelinkOperation);

    /// <summary>
    /// Relation list defaults to the owner's complete relation set; an optional
    /// workspace node selector returns only the explicit endpoint neighborhood.
    /// Each row carries the shared service's live revision, provenance and review
    /// state; agents use their separately scoped projection.
    /// </summary>
    private static async Task<int> RelationListAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--workspace-node-id");
        var workspaceNodeId = options.Optional("--workspace-node-id");
        if (workspaceNodeId is not null && !ServiceSettingsLoader.IsSafeIdentifier(workspaceNodeId))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerRelationListOperation,
                ResourceId: workspaceNodeId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "relations"))
        {
            WriteServiceError(result);
            return 3;
        }

        PrintRelations(result.Reply);
        return 0;
    }

    private static async Task<int> RelationReadAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--resource-revision");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId))
        {
            return Usage();
        }

        long? revision = null;
        if (options.Optional("--resource-revision") is { } revisionText)
        {
            if (!long.TryParse(revisionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed < 1)
            {
                return Usage();
            }

            revision = parsed;
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.RelationReadOperation,
                ResourceId: resourceId, ResourceRevision: revision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "relation"))
        {
            WriteServiceError(result);
            return 3;
        }

        PrintRelation(result.Reply);
        return 0;
    }

    private static void PrintRelation(JsonElement reply)
    {
        if (reply.TryGetProperty("relation", out var relation) && relation.ValueKind == JsonValueKind.Object)
        {
            PrintRelationElement(relation);
        }
    }

    private static void PrintRelations(JsonElement reply)
    {
        if (!reply.TryGetProperty("relations", out var relations) || relations.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        Console.WriteLine($"RELATIONS count={relations.GetArrayLength()}");
        foreach (var relation in relations.EnumerateArray())
        {
            if (relation.ValueKind == JsonValueKind.Object)
            {
                PrintRelationElement(relation);
            }
        }
    }

    private static void PrintRelationCandidates(JsonElement reply)
    {
        var status = JsonValueText(reply, "status");
        var truncated = reply.TryGetProperty("relationCandidatesTruncated", out var truncatedValue) &&
            truncatedValue.ValueKind == JsonValueKind.True;
        Console.WriteLine($"RELATION RESOLUTION status={status} truncated={truncated}");
        if (reply.TryGetProperty("relationCandidates", out var candidates) && candidates.ValueKind == JsonValueKind.Array)
        {
            foreach (var candidate in candidates.EnumerateArray())
            {
                Console.WriteLine(
                    $"CANDIDATE id={JsonValueText(candidate, "resourceId")} kind={JsonValueText(candidate, "endpointKind")} " +
                    $"revision={JsonValueText(candidate, "revision")} title={OptionalText(candidate, "title")}");
            }
        }

        if (string.Equals(status, "relation_ambiguous", StringComparison.Ordinal))
        {
            Console.WriteLine("clarification_required=true mutation_performed=false");
        }
    }

    private static void PrintRelationElement(JsonElement relation)
    {
        Console.WriteLine(
            $"RELATION id={JsonValueText(relation, "id")} zone={JsonValueText(relation, "zoneId")} " +
            $"revision={JsonValueText(relation, "revision")} kind={JsonValueText(relation, "kind")} " +
            $"state={JsonValueText(relation, "state")} origin={JsonValueText(relation, "origin")}");
        if (relation.TryGetProperty("from", out var from) && from.ValueKind == JsonValueKind.Object)
        {
            Console.WriteLine(
                $"from resource={JsonValueText(from, "resourceId")} kind={JsonValueText(from, "endpointKind")} " +
                $"revision={JsonValueText(from, "revision")} span={SpanText(from)}{WorkspacePinText(from)}");
        }

        if (relation.TryGetProperty("to", out var to) && to.ValueKind == JsonValueKind.Object)
        {
            Console.WriteLine(
                $"to resource={JsonValueText(to, "resourceId")} kind={JsonValueText(to, "endpointKind")} " +
                $"revision={JsonValueText(to, "revision")} span={SpanText(to)}{WorkspacePinText(to)}");
        }

        Console.WriteLine($"executor={JsonValueText(relation, "executor")} method={JsonValueText(relation, "creationMethod")} recordedUtc={JsonValueText(relation, "recordedAtUtc")} stateExecutor={JsonValueText(relation, "stateExecutor")} stateRecordedUtc={JsonValueText(relation, "stateRecordedAtUtc")}");
        Console.WriteLine($"reason={JsonValueText(relation, "reason")}");
        if (relation.TryGetProperty("stateReason", out var stateReason) && stateReason.ValueKind == JsonValueKind.String)
        {
            Console.WriteLine($"stateReason={stateReason.GetString()}");
        }

        if (relation.TryGetProperty("history", out var history) && history.ValueKind == JsonValueKind.Array)
        {
            foreach (var act in history.EnumerateArray())
            {
                Console.WriteLine(
                    $"history action={JsonValueText(act, "action")} state={JsonValueText(act, "state")} " +
                    $"actor={JsonValueText(act, "actor")} method={JsonValueText(act, "method")} " +
                    $"expectedRevision={JsonValueText(act, "expectedRelationRevision")} " +
                    $"recordedUtc={JsonValueText(act, "recordedAtUtc")} reason={JsonValueText(act, "reason")}");
            }
        }

        if (relation.TryGetProperty("requestEvidence", out var evidence) && evidence.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in evidence.EnumerateArray())
            {
                Console.WriteLine(
                    $"request action={JsonValueText(entry, "action")} executor={JsonValueText(entry, "executor")} " +
                    $"recordedUtc={JsonValueText(entry, "recordedAtUtc")} text={JsonValueText(entry, "text")}");
            }
        }

        if (relation.TryGetProperty("review", out var review) && review.ValueKind == JsonValueKind.Object)
        {
            var reasons = review.TryGetProperty("reasons", out var reasonList) && reasonList.ValueKind == JsonValueKind.Array
                ? string.Join(",", reasonList.EnumerateArray().Select(value => value.GetString()))
                : string.Empty;
            var stale = review.TryGetProperty("staleResourceIds", out var staleList) && staleList.ValueKind == JsonValueKind.Array
                ? string.Join(",", staleList.EnumerateArray().Select(value => value.GetString()))
                : string.Empty;
            Console.WriteLine($"review={JsonValueText(review, "state")} reasons={reasons} stale={stale}");
        }
    }

    private static string SpanText(JsonElement endpoint) =>
        endpoint.TryGetProperty("span", out var span) && span.ValueKind == JsonValueKind.Object
            ? $"{JsonValueText(span, "start")}-{JsonValueText(span, "end")}"
            : "none";

    private static string WorkspacePinText(JsonElement endpoint)
    {
        if (!endpoint.TryGetProperty("workspacePin", out var pin) || pin.ValueKind != JsonValueKind.Object)
        {
            return string.Empty;
        }

        var digest = pin.TryGetProperty("sha256", out var sha) && sha.ValueKind == JsonValueKind.String
            ? $" sha256={sha.GetString()}"
            : string.Empty;
        var treeRevision = pin.TryGetProperty("treeRevision", out var tree) && tree.ValueKind == JsonValueKind.Number
            ? $" treeRevision={tree.GetInt64().ToString(CultureInfo.InvariantCulture)}"
            : string.Empty;
        return digest + treeRevision;
    }

    /// <summary>
    /// Creates the lifecycle record of one subject item. The resource ID is
    /// the subject item, never a lifecycle identity: the record ID, zone and
    /// initial states are derived server-side.
    /// </summary>
    private static async Task<int> LifecycleCreateAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--input-file", "--reason", "--method");
        var controlPipe = ControlPipe(options);
        var subjectId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(subjectId))
        {
            return Usage();
        }

        var content = await ReadLifecycleDraftAsync(options).ConfigureAwait(false);
        if (content is null)
        {
            return Usage();
        }

        try
        {
            if (content.Length is <= 0 or > 1024 * 1024)
            {
                Console.Error.WriteLine("ERROR invalid_lifecycle_size");
                return 4;
            }

            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.LifecycleCreateOperation,
                    ResourceId: subjectId, ContentBase64: Convert.ToBase64String(content))).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "lifecycle_created"))
            {
                WriteServiceError(result);
                return 4;
            }

            var revision = result.Reply.TryGetProperty("resourceRevision", out var value) ? value.GetInt64() : 0;
            PrintLifecycle(result.Reply);
            Console.WriteLine($"LIFECYCLE stored revision={revision}");
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(content);
        }
    }

    private static async Task<int> LifecycleReadAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--resource-revision");
        var controlPipe = ControlPipe(options);
        var subjectId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(subjectId))
        {
            return Usage();
        }

        long? revision = null;
        if (options.Optional("--resource-revision") is { } revisionText)
        {
            if (!long.TryParse(revisionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed < 1)
            {
                return Usage();
            }

            revision = parsed;
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.LifecycleReadOperation,
                ResourceId: subjectId, ResourceRevision: revision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "lifecycle"))
        {
            WriteServiceError(result);
            return 3;
        }

        PrintLifecycle(result.Reply);
        return 0;
    }

    /// <summary>
    /// Reads one retained historical revision of a subject back: the archived
    /// envelope, the archive resource that holds it, and both revisions.
    /// </summary>
    private static async Task<int> LifecycleRetainedReadAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--resource-revision");
        var controlPipe = ControlPipe(options);
        var subjectId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(subjectId) ||
            !long.TryParse(options.Required("--resource-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var revision) ||
            revision < 1)
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.LifecycleRetainedRevisionReadOperation,
                ResourceId: subjectId, ResourceRevision: revision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "retained_revision") ||
            !result.Reply.TryGetProperty("retainedRevision", out var retained) ||
            retained.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        if (retained.TryGetProperty("subject", out var subject) && subject.ValueKind == JsonValueKind.Object)
        {
            PrintMemoryItemElement(subject);
        }

        Console.WriteLine($"RETAINED archive={JsonValueText(retained, "archiveResourceId")} archiveRevision={JsonValueText(retained, "archiveRevision")} subjectRevision={JsonValueText(retained, "subjectRevision")}");
        return 0;
    }

    private static async Task<int> LifecycleTransitionAsync(CommandOptions options, string transitionOperation)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--expected-revision", "--input-file", "--reason", "--replacement");
        var controlPipe = ControlPipe(options);
        var subjectId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(subjectId))
        {
            return Usage();
        }

        if (!long.TryParse(options.Required("--expected-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var expectedRevision) ||
            expectedRevision < 1)
        {
            return Usage();
        }

        var content = await ReadLifecycleTransitionAsync(options, transitionOperation).ConfigureAwait(false);
        if (content is { Length: <= 0 or > 1024 * 1024 })
        {
            Console.Error.WriteLine("ERROR invalid_lifecycle_size");
            return 4;
        }

        try
        {
            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, transitionOperation,
                    ResourceId: subjectId,
                    ContentBase64: content is null ? null : Convert.ToBase64String(content),
                    ResourceRevision: expectedRevision)).ConfigureAwait(false);
            var expectedStatus = LifecycleStatusName(transitionOperation);
            if (!result.Success || !HasStatus(result.Reply, expectedStatus))
            {
                WriteServiceError(result);
                return 4;
            }

            var revision = result.Reply.TryGetProperty("resourceRevision", out var value) ? value.GetInt64() : 0;
            PrintLifecycle(result.Reply);
            Console.WriteLine($"LIFECYCLE stored revision={revision}");
            return 0;
        }
        finally
        {
            if (content is { Length: > 0 })
            {
                CryptographicOperations.ZeroMemory(content);
            }
        }
    }

    private static string LifecycleStatusName(string transitionOperation) => transitionOperation switch
    {
        ServiceRequestHandler.LifecyclePublishOperation => "lifecycle_published",
        ServiceRequestHandler.LifecycleRejectProposalOperation => "lifecycle_rejected",
        ServiceRequestHandler.LifecycleWithdrawOperation => "lifecycle_withdrawn",
        ServiceRequestHandler.LifecycleReProposeOperation => "lifecycle_reproposed",
        ServiceRequestHandler.LifecycleResolveQuestionOperation => "lifecycle_question_resolved",
        ServiceRequestHandler.LifecycleReopenQuestionOperation => "lifecycle_question_reopened",
        ServiceRequestHandler.LifecycleCompleteIntentionOperation => "lifecycle_intention_completed",
        ServiceRequestHandler.LifecycleCancelIntentionOperation => "lifecycle_intention_cancelled",
        ServiceRequestHandler.LifecycleSupersedeIntentionOperation => "lifecycle_intention_superseded",
        ServiceRequestHandler.LifecycleNotifyOperation => "lifecycle_intention_notified",
        ServiceRequestHandler.LifecycleAcknowledgeOperation => "lifecycle_intention_acknowledged",
        ServiceRequestHandler.LifecycleSetValidityOperation => "lifecycle_validity_set",
        _ => "lifecycle_revision_retained"
    };

    private static void PrintLifecycle(JsonElement reply)
    {
        if (!reply.TryGetProperty("lifecycle", out var record) || record.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        Console.WriteLine($"LIFECYCLE id={JsonValueText(record, "id")} subject={JsonValueText(record, "subjectResourceId")} subjectKind={JsonValueText(record, "subjectKind")} zone={JsonValueText(record, "zoneId")} revision={JsonValueText(record, "revision")}");
        Console.WriteLine($"publication={JsonValueText(record, "publication")} question={OptionalText(record, "question")} intention={OptionalText(record, "intention")} supersededBy={OptionalText(record, "supersededBy")}");
        Console.WriteLine($"notified={JsonFlagText(record, "notified")} notifiedUtc={OptionalText(record, "notifiedAtUtc")} acknowledged={JsonFlagText(record, "acknowledged")} acknowledgedUtc={OptionalText(record, "acknowledgedAtUtc")}");
        Console.WriteLine($"occurred={LifecycleStampText(record, "occurred")} recorded={LifecycleStampText(record, "recorded")} validFrom={LifecycleStampText(record, "validFrom")} validUntil={LifecycleStampText(record, "validUntil")} reviewAfter={LifecycleStampText(record, "reviewAfter")}");
        Console.WriteLine($"executor={JsonValueText(record, "executor")} method={JsonValueText(record, "creationMethod")} recordedUtc={JsonValueText(record, "recordedAtUtc")} reason={JsonValueText(record, "reason")}");
        if (record.TryGetProperty("retainedRevisions", out var retained) && retained.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in retained.EnumerateArray())
            {
                Console.WriteLine($"RETAINED revision={JsonValueText(entry, "subjectRevision")} archive={JsonValueText(entry, "archiveResourceId")} executor={JsonValueText(entry, "executor")} recordedUtc={JsonValueText(entry, "recordedAtUtc")}");
            }
        }

        if (record.TryGetProperty("history", out var history) && history.ValueKind == JsonValueKind.Array)
        {
            foreach (var change in history.EnumerateArray())
            {
                Console.WriteLine($"HISTORY aspect={JsonValueText(change, "aspect")} act={JsonValueText(change, "act")} from={JsonValueText(change, "fromState")} to={JsonValueText(change, "toState")} executor={JsonValueText(change, "executor")} recordedUtc={JsonValueText(change, "recordedAtUtc")} rationale={OptionalText(change, "rationale")} replacement={OptionalText(change, "replacementResourceId")}");
            }
        }
    }

    /// <summary>
    /// One temporal stamp as it is actually known: unknown, an exact instant
    /// with its preserved zone, or the wall-clock fields at the recorded
    /// precision. A coarse stamp never prints a fabricated date.
    /// </summary>
    private static string LifecycleStampText(JsonElement record, string name)
    {
        if (!record.TryGetProperty(name, out var stamp) || stamp.ValueKind != JsonValueKind.Object)
        {
            return "none";
        }

        var precision = JsonValueText(stamp, "precision");
        if (string.Equals(precision, "unknown", StringComparison.Ordinal))
        {
            return "unknown";
        }

        var zone = stamp.TryGetProperty("timeZoneOffsetMinutes", out var offsetValue) &&
            offsetValue.ValueKind == JsonValueKind.Number
            ? LifecycleZoneText(offsetValue.GetInt32())
            : "unknown";
        if (string.Equals(precision, "exact", StringComparison.Ordinal))
        {
            return $"exact:{JsonValueText(stamp, "instantUtc")}@{zone}";
        }

        var year = JsonValueText(stamp, "localYear");
        if (string.Equals(precision, "day", StringComparison.Ordinal))
        {
            return $"day:{year}-{JsonValueText(stamp, "localMonth")}-{JsonValueText(stamp, "localDay")}@{zone}";
        }

        if (string.Equals(precision, "month", StringComparison.Ordinal))
        {
            return $"month:{year}-{JsonValueText(stamp, "localMonth")}@{zone}";
        }

        if (string.Equals(precision, "quarter", StringComparison.Ordinal))
        {
            return $"quarter:{year}-Q{JsonValueText(stamp, "localQuarter")}@{zone}";
        }

        return $"year:{year}@{zone}";
    }

    private static string LifecycleZoneText(int offsetMinutes)
    {
        var absolute = Math.Abs(offsetMinutes);
        var sign = offsetMinutes < 0 ? "-" : "+";
        return sign + (absolute / 60).ToString("00", CultureInfo.InvariantCulture) + ":" +
            (absolute % 60).ToString("00", CultureInfo.InvariantCulture);
    }

    private static async Task<int> ProvisionAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var controlPipe = ControlPipe(options);
        var passphrase = ReadSecret("New vault passphrase: ");
        var confirmation = ReadSecret("Confirm vault passphrase: ");
        if (passphrase is null || confirmation is null)
        {
            Console.Error.WriteLine("ERROR credential_required");
            return 3;
        }

        if (passphrase.Length < 12 || !string.Equals(passphrase, confirmation, StringComparison.Ordinal))
        {
            Console.Error.WriteLine("ERROR passphrase_mismatch_or_too_short");
            return 3;
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerVaultProvisionOperation, Passphrase: passphrase)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "provisioned") ||
            !result.Reply.TryGetProperty("recoveryCode", out var recovery) || recovery.ValueKind != JsonValueKind.String)
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine("RECOVERY KEY (save outside the vault; shown once): " + recovery.GetString());
        Console.WriteLine("VAULT provisioned; currently unlocked");
        return 0;
    }

    private static async Task<int> UnlockAsync(CommandOptions options, bool useRecoveryCode)
    {
        options.RequireOnly("--control-pipe");
        var controlPipe = ControlPipe(options);
        var credential = ReadSecret(useRecoveryCode ? "Vault recovery key: " : "Vault passphrase: ");
        if (string.IsNullOrEmpty(credential))
        {
            Console.Error.WriteLine("ERROR credential_required");
            return 3;
        }

        var operation = useRecoveryCode
            ? ServiceRequestHandler.OwnerVaultRecoverOperation
            : ServiceRequestHandler.OwnerVaultUnlockOperation;
        var request = useRecoveryCode
            ? new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, operation, RecoveryCode: credential)
            : new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, operation, Passphrase: credential);
        var result = await InvokeOwnerAsync(controlPipe, request).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "unlocked"))
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine("VAULT unlocked");
        return 0;
    }

    private static async Task<int> LockAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerVaultLockOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "locked"))
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine("VAULT locked; in-flight private operations drained");
        return 0;
    }

    /// <summary>
    /// S8-T3 the owner schema upgrade: one owner act that raises an old vault
    /// to the content schema this build writes. The service must be locked, the
    /// credential is read from the console (never argv), and the act leaves the
    /// vault locked. A wrong or missing credential writes nothing.
    /// </summary>
    private static async Task<int> UpgradeAsync(CommandOptions options, bool useRecoveryCode)
    {
        options.RequireOnly("--control-pipe");
        var controlPipe = ControlPipe(options);
        var credential = ReadSecret(useRecoveryCode ? "Vault recovery key: " : "Vault passphrase: ");
        if (string.IsNullOrEmpty(credential))
        {
            Console.Error.WriteLine("ERROR credential_required");
            return 3;
        }

        var request = useRecoveryCode
            ? new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerVaultUpgradeOperation, RecoveryCode: credential)
            : new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerVaultUpgradeOperation, Passphrase: credential);
        var result = await InvokeOwnerAsync(controlPipe, request).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "upgraded") ||
            !result.Reply.TryGetProperty("vaultUpgrade", out var summary) || summary.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 4;
        }

        var alreadyCurrent = summary.TryGetProperty("alreadyCurrent", out var flag) && flag.ValueKind == JsonValueKind.True;
        var resumed = summary.TryGetProperty("resumed", out var resumedFlag) && resumedFlag.ValueKind == JsonValueKind.True;
        Console.WriteLine(
            (alreadyCurrent ? "UPGRADE current" : "UPGRADE complete") +
            " id=" + (JsonText(summary, "upgradeId") ?? "none") +
            " from=" + FormatSchemaReport(summary, "from") +
            " to=" + FormatSchemaReport(summary, "to") +
            " records=" + JsonInt(summary, "migratedRecords") +
            " control=" + JsonInt(summary, "migratedControlStates") +
            " resumed=" + (resumed ? "true" : "false") +
            " rollbackBytes=" + JsonLong(summary, "rollbackBytes") +
            " rollback=" + (JsonText(summary, "rollbackPath") is { Length: > 0 } path ? path : "none"));
        return 0;
    }

    /// <summary>
    /// S8-T3 the owner rollback: restore the files the last upgrade wrote, or
    /// with <c>--discard true</c> drop the rollback point. The service must be
    /// locked and the same credential is required.
    /// </summary>
    private static async Task<int> RollbackAsync(CommandOptions options, bool useRecoveryCode)
    {
        options.RequireOnly("--control-pipe", "--discard");
        var controlPipe = ControlPipe(options);
        var discard = string.Equals(options.Optional("--discard"), "true", StringComparison.OrdinalIgnoreCase);
        var credential = ReadSecret(useRecoveryCode ? "Vault recovery key: " : "Vault passphrase: ");
        if (string.IsNullOrEmpty(credential))
        {
            Console.Error.WriteLine("ERROR credential_required");
            return 3;
        }

        var request = useRecoveryCode
            ? new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerVaultRollbackOperation, RecoveryCode: credential, DiscardRollback: discard)
            : new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerVaultRollbackOperation, Passphrase: credential, DiscardRollback: discard);
        var result = await InvokeOwnerAsync(controlPipe, request).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "rolled_back") ||
            !result.Reply.TryGetProperty("vaultRollback", out var summary) || summary.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 4;
        }

        var discarded = summary.TryGetProperty("discarded", out var flag) && flag.ValueKind == JsonValueKind.True;
        Console.WriteLine(
            (discarded ? "ROLLBACK discarded" : "ROLLBACK complete") +
            " id=" + (JsonText(summary, "upgradeId") ?? "none") +
            " restored=" + JsonInt(summary, "restoredFiles") +
            " skipped=" + JsonInt(summary, "skippedFiles") +
            " format=" + FormatSchemaReport(summary, "restored"));
        return 0;
    }

    /// <summary>
    /// The schema profile of an upgrade or rollback summary, in the one compact
    /// form the owner reads: the control state version and, per canonical
    /// family, the stored version and how many records it covers.
    /// </summary>
    private static string FormatSchemaReport(JsonElement summary, string property)
    {
        if (!summary.TryGetProperty(property, out var report) || report.ValueKind != JsonValueKind.Object)
        {
            return "unknown";
        }

        var parts = new List<string> { "control:" + JsonInt(report, "controlSchema") };
        if (report.TryGetProperty("canonical", out var canonical) && canonical.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in canonical.EnumerateArray())
            {
                parts.Add((JsonText(entry, "family") ?? "unknown") + ":" +
                    JsonInt(entry, "schemaVersion") + "(" + JsonInt(entry, "records") + ")");
            }
        }

        return string.Join(",", parts);
    }

    private static string? JsonText(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static int JsonInt(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.TryGetInt32(out var number) ? number : 0;

    private static long JsonLong(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.TryGetInt64(out var number) ? number : 0;

    /// <summary>
    /// S8-T2 the owner backup act: one encrypted snapshot of the unlocked
    /// vault. The file holds the encrypted snapshot and the wrapped key
    /// envelope, never the data key, a credential, a session or a token.
    /// </summary>
    private static async Task<int> BackupAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--output-file");
        var controlPipe = ControlPipe(options);
        var outputFile = options.Required("--output-file");
        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerVaultBackupOperation,
                BackupPath: outputFile)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "backed_up") ||
            !result.Reply.TryGetProperty("backup", out var backup))
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine(
            $"BACKUP written id={JsonValueText(backup, "backupId")} path={JsonValueText(backup, "path")} " +
            $"bytes={JsonNumberText(backup, "bytes")} records={JsonNumberText(backup, "recordCount")} " +
            $"manifestRevision={JsonNumberText(backup, "manifestRevision")} " +
            $"workspaceNodes={JsonNumberText(backup, "workspaceNodeCount")} " +
            $"workspaceRevisions={JsonNumberText(backup, "workspaceContentRevisionCount")} " +
            $"workspaceTombstones={JsonNumberText(backup, "workspaceTombstoneCount")}");
        return 0;
    }

    /// <summary>
    /// S8-T2 the owner restore act: one encrypted backup becomes a clean
    /// vault directory. The owner presents the passphrase or the recovery
    /// code; a wrong credential or a damaged backup fails closed with nothing
    /// written and no reset.
    /// </summary>
    private static async Task<int> RestoreAsync(CommandOptions options, bool useRecoveryCode)
    {
        options.RequireOnly("--control-pipe", "--backup-file", "--target-directory");
        var controlPipe = ControlPipe(options);
        var backupFile = options.Required("--backup-file");
        var targetDirectory = options.Required("--target-directory");
        var credential = ReadSecret(useRecoveryCode ? "Backup recovery key: " : "Vault passphrase: ");
        if (string.IsNullOrEmpty(credential))
        {
            Console.Error.WriteLine("ERROR credential_required");
            return 3;
        }

        var request = useRecoveryCode
            ? new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerVaultRestoreOperation,
                BackupPath: backupFile,
                TargetPath: targetDirectory,
                RecoveryCode: credential)
            : new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerVaultRestoreOperation,
                BackupPath: backupFile,
                TargetPath: targetDirectory,
                Passphrase: credential);
        var result = await InvokeOwnerAsync(controlPipe, request).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "restored") ||
            !result.Reply.TryGetProperty("restore", out var restore))
        {
            WriteServiceError(result);
            return 3;
        }

        var withheldRecords = JsonNumberText(restore, "purgedRecordsWithheld");
        var withheldWorkspace = JsonNumberText(restore, "purgedWorkspaceNodesWithheld");
        var withheldCatalog = JsonNumberText(restore, "purgedCatalogEntriesWithheld");
        Console.WriteLine(
            $"RESTORE written id={JsonValueText(restore, "backupId")} path={JsonValueText(restore, "path")} " +
            $"records={JsonNumberText(restore, "recordCount")} liveGrants={JsonNumberText(restore, "liveGrantsRestored")} " +
            $"consumedTokens={JsonNumberText(restore, "consumedTokensPreserved")} " +
            $"workspaceNodes={JsonNumberText(restore, "workspaceNodeCount")} " +
            $"workspaceRevisions={JsonNumberText(restore, "workspaceContentRevisionCount")} " +
            $"purgedRecordsWithheld={withheldRecords} purgedWorkspaceNodesWithheld={withheldWorkspace} " +
            $"purgedCatalogEntriesWithheld={withheldCatalog}");
        if (!string.Equals(withheldRecords, "0", StringComparison.Ordinal) ||
            !string.Equals(withheldWorkspace, "0", StringComparison.Ordinal) ||
            !string.Equals(withheldCatalog, "0", StringComparison.Ordinal))
        {
            Console.WriteLine(
                "RESTORE PURGE LEDGER re-applied: identities this installation already purged were withheld from the " +
                "restored records, workspace and catalog; the restored vault keeps the merged encrypted purge ledger.");
        }
        Console.WriteLine(
            "RESTORE DISCLOSURE rollback is a whole-vault restore of one verified encrypted backup to a separate new directory, not a per-record undo or an in-place downgrade. Writes, exports and revisions made after that backup are not in it and are excluded; confirm them separately before switching the data root. No live grant, session or redeemable token is restored, purged identities stay purged, and older 1.0/1.1 binaries are not promised to read a post-1.8 vault.");

        return 0;
    }

    /// <summary>
    /// S8-T2 the owner export act: the records the owner selected leave the
    /// vault as one readable plaintext file. The file is written once and
    /// never over an existing file; a copy that was made is not revoked by a
    /// later purge or lock.
    /// </summary>
    private static async Task<int> ExportAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-ids", "--output-file",
            "--include-relations", "--include-lifecycle-states");
        var controlPipe = ControlPipe(options);
        var resourceIds = ParseIdentifiers(options.Required("--resource-ids"));
        var outputFile = options.Required("--output-file");
        var includeRelations = ParseBooleanOption(options.Optional("--include-relations"));
        var includeLifecycle = ParseBooleanOption(options.Optional("--include-lifecycle-states"));
        if (resourceIds is null || resourceIds.Length == 0)
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerExportOperation,
                ResourceIds: resourceIds,
                IncludeRelations: includeRelations,
                IncludeLifecycleStates: includeLifecycle)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "exported") ||
            !result.Reply.TryGetProperty("contentBase64", out var content) ||
            content.ValueKind != JsonValueKind.String)
        {
            WriteServiceError(result);
            return 3;
        }

        var bytes = Convert.FromBase64String(content.GetString() ?? string.Empty);
        try
        {
            await using (var output = new FileStream(outputFile, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await output.WriteAsync(bytes).ConfigureAwait(false);
                await output.FlushAsync().ConfigureAwait(false);
            }

            result.Reply.TryGetProperty("export", out var export);
            Console.WriteLine(
                $"EXPORT written path={outputFile} bytes={bytes.LongLength.ToString(CultureInfo.InvariantCulture)} " +
                $"records={JsonNumberText(export, "recordCount")} relations={JsonNumberText(export, "relationCount")} " +
                $"withheldCitations={JsonNumberText(export, "withheldCitationCount")} " +
                $"withheldRelations={JsonNumberText(export, "withheldRelationCount")}");
            return 0;
        }
        catch (IOException)
        {
            Console.Error.WriteLine("ERROR export_file_unwritable");
            return 4;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private static bool ParseBooleanOption(string? value)
    {
        if (value is null)
        {
            return false;
        }

        if (bool.TryParse(value, out var parsed))
        {
            return parsed;
        }

        throw new ArgumentException("A boolean option must be true or false.");
    }

    private static async Task<int> GrantAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--zone-id", "--collection-id", "--resource-ids", "--operations",
            "--destination-resource-ids", "--expires-at-utc", "--provider", "--model", "--max-cost-usd", "--handoff-file");
        var controlPipe = ControlPipe(options);
        var zoneId = options.Optional("--zone-id");
        var collectionId = options.Optional("--collection-id");
        var resourceIds = ParseIdentifiers(options.Optional("--resource-ids"));
        var selectorCount = (zoneId is null ? 0 : 1) + (collectionId is null ? 0 : 1) + (resourceIds is null ? 0 : 1);
        if (selectorCount != 1 ||
            (zoneId is not null && !ServiceSettingsLoader.IsSafeIdentifier(zoneId)) ||
            (collectionId is not null && !ServiceSettingsLoader.IsSafeIdentifier(collectionId)))
        {
            return Usage();
        }

        var operations = ParseOperations(options.Optional("--operations"));
        var destinationIds = ParseIdentifiers(options.Optional("--destination-resource-ids"));
        if (resourceIds?.Any(resourceId => !ServiceSettingsLoader.IsSafeIdentifier(resourceId)) == true ||
            destinationIds?.Any(resourceId => !ServiceSettingsLoader.IsSafeIdentifier(resourceId)) == true)
        {
            return Usage();
        }

        var expiryText = options.Required("--expires-at-utc");
        var hasExplicitUtcSuffix = expiryText.EndsWith('Z') ||
            expiryText.EndsWith("+00:00", StringComparison.Ordinal);
        if (!hasExplicitUtcSuffix ||
            !DateTimeOffset.TryParse(expiryText, CultureInfo.InvariantCulture, DateTimeStyles.None, out var expiresAtUtc) ||
            expiresAtUtc.Offset != TimeSpan.Zero)
        {
            return Usage();
        }

        var provider = options.Optional("--provider");
        var model = options.Optional("--model");
        decimal? maximumCostUsd = null;
        if (options.Optional("--max-cost-usd") is { } costText)
        {
            if (!decimal.TryParse(costText, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedCost))
            {
                return Usage();
            }

            maximumCostUsd = parsedCost;
        }

        var handoffPath = options.Required("--handoff-file");
        var previewResult = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerScopePreviewOperation,
                ZoneId: zoneId,
                ResourceIds: resourceIds,
                Operations: operations,
                DestinationResourceIds: destinationIds,
                ExpiresAtUtc: expiresAtUtc,
                Provider: provider,
                Model: model,
                MaximumCostUsd: maximumCostUsd,
                CollectionId: collectionId)).ConfigureAwait(false);
        if (!previewResult.Success || !HasStatus(previewResult.Reply, "scope_preview") ||
            !previewResult.Reply.TryGetProperty("scopePreview", out var preview) ||
            preview.ValueKind != JsonValueKind.Object ||
            !preview.TryGetProperty("previewId", out var previewIdValue) ||
            previewIdValue.ValueKind != JsonValueKind.String ||
            !preview.TryGetProperty("resources", out var resources) ||
            resources.ValueKind != JsonValueKind.Array ||
            !preview.TryGetProperty("operations", out var grantedOperations) ||
            grantedOperations.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(previewResult);
            return 3;
        }

        Console.WriteLine("SCOPE PREVIEW (concrete resource revisions)");
        if (preview.TryGetProperty("collectionId", out var selectedCollection) && selectedCollection.ValueKind == JsonValueKind.String)
        {
            Console.WriteLine("collection=" + selectedCollection.GetString());
        }
        PrintResources("source", resources);
        if (preview.TryGetProperty("destinationResources", out var destinations) && destinations.ValueKind == JsonValueKind.Array)
        {
            PrintResources("destination", destinations);
        }

        Console.WriteLine("operations=" + string.Join(",", grantedOperations.EnumerateArray().Select(value => value.GetString())));
        if (preview.TryGetProperty("expiresAtUtc", out var expiry))
        {
            Console.WriteLine("expiresUtc=" + expiry.GetString());
        }

        if (preview.TryGetProperty("egress", out var egress) && egress.ValueKind == JsonValueKind.Object)
        {
            Console.WriteLine($"egress={JsonValueText(egress, "provider")}/{JsonValueText(egress, "model")} maxCostUsd={JsonValueText(egress, "maximumCostUsd")}");
        }

        Console.Write("Type ISSUE to approve this exact frozen scope: ");
        if (!string.Equals(Console.ReadLine(), "ISSUE", StringComparison.Ordinal))
        {
            Console.WriteLine("CANCELLED; no token issued");
            return 3;
        }

        OwnerTokenHandoff handoff;
        try
        {
            handoff = OwnerTokenHandoff.Create(handoffPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or Win32Exception)
        {
            Console.Error.WriteLine("ERROR handoff_destination_unavailable");
            return 3;
        }

        using (handoff)
        {
            var issueResult = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                    ServiceRequestHandler.OwnerScopeIssueOperation,
                    PreviewId: previewIdValue.GetString())).ConfigureAwait(false);
            if (!issueResult.Success || !HasStatus(issueResult.Reply, "token_issued") ||
                !issueResult.Reply.TryGetProperty("grantId", out var grantId) ||
                grantId.ValueKind != JsonValueKind.String ||
                !issueResult.Reply.TryGetProperty("token", out var token) ||
                token.ValueKind != JsonValueKind.String)
            {
                WriteServiceError(issueResult);
                return 3;
            }

            try
            {
                handoff.WriteToken(token.GetString() ?? string.Empty);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or Win32Exception)
            {
                Console.Error.WriteLine("ERROR token_handoff_failed");
                return 4;
            }

            Console.WriteLine($"GRANT issued id={grantId.GetString()}; owner-only token handoff={handoff.Path}; token redacted");
            return 0;
        }
    }

    private static async Task<int> ListGrantsAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerScopeListOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "scope_grants") ||
            !result.Reply.TryGetProperty("scopeGrants", out var grants) || grants.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 3;
        }

        foreach (var grant in grants.EnumerateArray())
        {
            var id = JsonValueText(grant, "grantId");
            var generation = JsonValueText(grant, "policyGeneration");
            var expires = JsonValueText(grant, "expiresAtUtc");
            var operations = grant.TryGetProperty("operations", out var operationValues) && operationValues.ValueKind == JsonValueKind.Array
                ? string.Join(",", operationValues.EnumerateArray().Select(value => value.GetString()))
                : string.Empty;
            Console.WriteLine($"GRANT id={id} generation={generation} expiresUtc={expires} operations={operations}");
            if (grant.TryGetProperty("resources", out var resources) && resources.ValueKind == JsonValueKind.Array)
            {
                PrintResources("source", resources);
            }

            if (grant.TryGetProperty("destinationResources", out var destinations) && destinations.ValueKind == JsonValueKind.Array)
            {
                PrintResources("destination", destinations);
            }

            if (grant.TryGetProperty("egress", out var egress) && egress.ValueKind == JsonValueKind.Object)
            {
                Console.WriteLine($"egress={JsonValueText(egress, "provider")}/{JsonValueText(egress, "model")} maxCostUsd={JsonValueText(egress, "maximumCostUsd")}");
            }
        }

        Console.WriteLine($"GRANTS count={grants.GetArrayLength()}");
        return 0;
    }
    private static async Task<int> WorkspaceSharePreviewAsync(CommandOptions options)
    {
        options.RequireOnly(
            "--control-pipe", "--folder-id", "--exclude-folder-ids", "--operations",
            "--expires-at-utc", "--provider", "--model", "--max-cost-usd");
        var controlPipe = ControlPipe(options);
        var folderId = options.Required("--folder-id");
        var excludedFolderIds = ParseIdentifiers(options.Optional("--exclude-folder-ids"));
        var operations = ParseOperations(options.Optional("--operations")) ?? new[] { WorkspaceFolderGrantAuthority.WorkspaceFileReadOperation };
        if (!ServiceSettingsLoader.IsSafeIdentifier(folderId) ||
            excludedFolderIds?.Any(id => !ServiceSettingsLoader.IsSafeIdentifier(id)) == true ||
            !operations.Contains(WorkspaceFolderGrantAuthority.WorkspaceFileReadOperation, StringComparer.Ordinal) ||
            operations.Any(operation =>
                !string.Equals(operation, WorkspaceFolderGrantAuthority.WorkspaceFileReadOperation, StringComparison.Ordinal) &&
                !string.Equals(operation, "provider.egress", StringComparison.Ordinal)))
        {
            return Usage();
        }

        var expiryText = options.Required("--expires-at-utc");
        if ((!expiryText.EndsWith('Z') && !expiryText.EndsWith("+00:00", StringComparison.Ordinal)) ||
            !DateTimeOffset.TryParse(expiryText, CultureInfo.InvariantCulture, DateTimeStyles.None, out var expiresAtUtc) ||
            expiresAtUtc.Offset != TimeSpan.Zero)
        {
            return Usage();
        }

        var provider = options.Optional("--provider");
        var model = options.Optional("--model");
        decimal? maximumCostUsd = null;
        if (options.Optional("--max-cost-usd") is { } costText &&
            decimal.TryParse(costText, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedCost))
        {
            maximumCostUsd = parsedCost;
        }
        else if (options.Optional("--max-cost-usd") is not null)
        {
            return Usage();
        }

        var hasEgress = provider is not null || model is not null || maximumCostUsd is not null;
        if (hasEgress != operations.Contains("provider.egress", StringComparer.Ordinal) ||
            hasEgress && (provider is null || model is null || maximumCostUsd is null))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceFolderGrantPreviewOperation,
                Operations: operations,
                ExpiresAtUtc: expiresAtUtc,
                Provider: provider,
                Model: model,
                MaximumCostUsd: maximumCostUsd,
                WorkspaceFolderId: folderId,
                WorkspaceExcludedFolderIds: excludedFolderIds)).ConfigureAwait(false);
        if (!result.Success || !TryGetWorkspaceFolderGrantPreview(result.Reply, out var preview))
        {
            WriteServiceError(result);
            return 3;
        }

        PrintWorkspaceFolderGrantPreview(preview);
        return 0;
    }

    private static async Task<int> WorkspaceShareNarrowAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--preview-id", "--exclude-folder-ids");
        var controlPipe = ControlPipe(options);
        var previewId = options.Required("--preview-id");
        var excludedFolderIds = ParseIdentifiers(options.Required("--exclude-folder-ids"));
        if (!Guid.TryParseExact(previewId, "N", out _) ||
            excludedFolderIds is null ||
            excludedFolderIds.Any(id => !ServiceSettingsLoader.IsSafeIdentifier(id)))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceFolderGrantNarrowOperation,
                PreviewId: previewId,
                WorkspaceExcludedFolderIds: excludedFolderIds)).ConfigureAwait(false);
        if (!result.Success || !TryGetWorkspaceFolderGrantPreview(result.Reply, out var preview))
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"WORKSPACE FOLDER NARROWED fromPreview={previewId} oldPreviewInvalidated=true");
        PrintWorkspaceFolderGrantPreview(preview);
        return 0;
    }

    private static async Task<int> WorkspaceShareApproveAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--preview-id", "--handoff-file");
        var controlPipe = ControlPipe(options);
        var previewId = options.Required("--preview-id");
        if (!Guid.TryParseExact(previewId, "N", out _))
        {
            return Usage();
        }
        var handoffPath = options.Required("--handoff-file");


        Console.Write("Type APPROVE to issue this exact workspace scope: ");
        if (!string.Equals(Console.ReadLine(), "APPROVE", StringComparison.Ordinal))
        {
            Console.WriteLine("CANCELLED; no grant issued");
            return 3;
        }

        OwnerTokenHandoff handoff;
        try
        {
            handoff = OwnerTokenHandoff.Create(handoffPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or Win32Exception)
        {
            Console.Error.WriteLine("ERROR handoff_destination_unavailable");
            return 3;
        }

        using (handoff)
        {
            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(
                    ServiceRequestHandler.CurrentProtocolVersion,
                    ServiceRequestHandler.OwnerWorkspaceFolderGrantIssueOperation,
                    PreviewId: previewId)).ConfigureAwait(false);
            if (!result.Success ||
                !HasStatus(result.Reply, "workspace_folder_grant_issued") ||
                !result.Reply.TryGetProperty("grantId", out var grantId) ||
                grantId.ValueKind != JsonValueKind.String ||
                !result.Reply.TryGetProperty("token", out var token) ||
                token.ValueKind != JsonValueKind.String)
            {
                WriteServiceError(result);
                return 3;
            }

            try
            {
                handoff.WriteToken(token.GetString() ?? string.Empty);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or Win32Exception)
            {
                Console.Error.WriteLine("ERROR token_handoff_failed");
                return 4;
            }

            Console.WriteLine($"WORKSPACE GRANT issued id={grantId.GetString()}; owner-only token handoff={handoff.Path}; token redacted");
            return 0;
        }
    }

    private static async Task<int> WorkspaceShareRejectAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--preview-id");
        var controlPipe = ControlPipe(options);
        var previewId = options.Required("--preview-id");
        if (!Guid.TryParseExact(previewId, "N", out _))
        {
            return Usage();
        }

        Console.Write("Type REJECT to decline this workspace scope: ");
        if (!string.Equals(Console.ReadLine(), "REJECT", StringComparison.Ordinal))
        {
            Console.WriteLine("CANCELLED; preview remains pending until expiry");
            return 3;
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceFolderGrantRejectOperation,
                PreviewId: previewId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_folder_grant_rejected"))
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"WORKSPACE GRANT rejected preview={previewId}; no grant created");
        return 0;
    }

    private static async Task<int> WorkspaceShareGrantsAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceFolderGrantListOperation)).ConfigureAwait(false);
        if (!result.Success ||
            !HasStatus(result.Reply, "workspace_folder_grants") ||
            !result.Reply.TryGetProperty("workspaceFolderGrants", out var grants) ||
            grants.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 3;
        }

        foreach (var grant in grants.EnumerateArray())
        {
            PrintWorkspaceFolderGrantSummary(grant);
        }

        Console.WriteLine($"WORKSPACE GRANTS count={grants.GetArrayLength()}");
        return 0;
    }

    private static async Task<int> WorkspaceShareRevokeAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--grant-id");
        var controlPipe = ControlPipe(options);
        var grantId = options.Required("--grant-id");
        if (!Guid.TryParseExact(grantId, "N", out _))
        {
            return Usage();
        }

        Console.Write("Type REVOKE to withdraw this workspace folder grant: ");
        if (!string.Equals(Console.ReadLine(), "REVOKE", StringComparison.Ordinal))
        {
            Console.WriteLine("CANCELLED; grant unchanged");
            return 3;
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceFolderGrantRevokeOperation,
                GrantId: grantId)).ConfigureAwait(false);
        if (!result.Success ||
            !HasStatus(result.Reply, "workspace_folder_grant_revoked") ||
            !result.Reply.TryGetProperty("grantId", out var revokedGrantId))
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"WORKSPACE GRANT revoked id={revokedGrantId.GetString()}");
        return 0;
    }
    private static async Task<int> WorkspaceContextPackPreviewAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--selection-json", "--expires-at-utc");
        var controlPipe = ControlPipe(options);
        var selectionText = options.Required("--selection-json");
        if (selectionText.Length is 0 or > 256 * 1024)
        {
            return Usage();
        }

        WorkspaceContextPackSelection? selection;
        try
        {
            selection = JsonSerializer.Deserialize<WorkspaceContextPackSelection>(selectionText, InputJsonOptions);
        }
        catch (JsonException)
        {
            return Usage();
        }

        var expiryText = options.Required("--expires-at-utc");
        if (selection is null ||
            (!expiryText.EndsWith('Z') && !expiryText.EndsWith("+00:00", StringComparison.Ordinal)) ||
            !DateTimeOffset.TryParse(expiryText, CultureInfo.InvariantCulture, DateTimeStyles.None, out var expiresAtUtc) ||
            expiresAtUtc.Offset != TimeSpan.Zero)
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceContextPackGrantPreviewOperation,
                ExpiresAtUtc: expiresAtUtc,
                WorkspaceContextPackSelection: selection)).ConfigureAwait(false);
        if (!result.Success || !TryGetWorkspaceContextPackPreview(result.Reply, out var preview))
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine(JsonSerializer.Serialize(preview, JsonOptions));
        return 0;
    }

    private static bool TryGetWorkspaceContextPackPreview(JsonElement reply, out JsonElement preview)
    {
        if (HasStatus(reply, "workspace_context_pack_grant_preview") &&
            reply.TryGetProperty("workspaceContextPackGrantPreview", out preview) &&
            preview.ValueKind == JsonValueKind.Object)
        {
            return true;
        }

        preview = default;
        return false;
    }

    private static async Task<int> WorkspaceContextPackApproveAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--preview-id", "--handoff-file");
        var controlPipe = ControlPipe(options);
        var previewId = options.Required("--preview-id");
        if (!Guid.TryParseExact(previewId, "N", out _))
        {
            return Usage();
        }

        var handoffPath = options.Required("--handoff-file");
        Console.Write("Type APPROVE to issue this exact workspace context-pack scope: ");
        if (!string.Equals(Console.ReadLine(), "APPROVE", StringComparison.Ordinal))
        {
            Console.WriteLine("CANCELLED; no context-pack grant issued");
            return 3;
        }

        OwnerTokenHandoff handoff;
        try
        {
            handoff = OwnerTokenHandoff.Create(handoffPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or Win32Exception)
        {
            Console.Error.WriteLine("ERROR handoff_destination_unavailable");
            return 3;
        }

        using (handoff)
        {
            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(
                    ServiceRequestHandler.CurrentProtocolVersion,
                    ServiceRequestHandler.OwnerWorkspaceContextPackGrantIssueOperation,
                    PreviewId: previewId)).ConfigureAwait(false);
            if (!result.Success ||
                !HasStatus(result.Reply, "workspace_context_pack_grant_issued") ||
                !result.Reply.TryGetProperty("grantId", out var grantId) ||
                grantId.ValueKind != JsonValueKind.String ||
                !result.Reply.TryGetProperty("token", out var token) ||
                token.ValueKind != JsonValueKind.String)
            {
                WriteServiceError(result);
                return 3;
            }

            try
            {
                handoff.WriteToken(token.GetString() ?? string.Empty);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or Win32Exception)
            {
                Console.Error.WriteLine("ERROR token_handoff_failed");
                return 4;
            }

            Console.WriteLine(
                $"WORKSPACE CONTEXT PACK GRANT issued id={grantId.GetString()}; owner-only token handoff={handoff.Path}; token redacted");
            return 0;
        }
    }

    private static async Task<int> WorkspaceContextPackRejectAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--preview-id");
        var previewId = options.Required("--preview-id");
        if (!Guid.TryParseExact(previewId, "N", out _))
        {
            return Usage();
        }

        Console.Write("Type REJECT to decline this workspace context-pack scope: ");
        if (!string.Equals(Console.ReadLine(), "REJECT", StringComparison.Ordinal))
        {
            Console.WriteLine("CANCELLED; preview remains pending until expiry");
            return 3;
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceContextPackGrantRejectOperation,
                PreviewId: previewId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_context_pack_grant_rejected"))
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"WORKSPACE CONTEXT PACK GRANT rejected preview={previewId}; no grant created");
        return 0;
    }

    private static async Task<int> WorkspaceContextPackGrantsAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceContextPackGrantListOperation)).ConfigureAwait(false);
        if (!result.Success ||
            !HasStatus(result.Reply, "workspace_context_pack_grants") ||
            !result.Reply.TryGetProperty("workspaceContextPackGrants", out var grants) ||
            grants.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 3;
        }

        foreach (var grant in grants.EnumerateArray())
        {
            Console.WriteLine(JsonSerializer.Serialize(grant, JsonOptions));
        }

        Console.WriteLine($"WORKSPACE CONTEXT PACK GRANTS count={grants.GetArrayLength()}");
        return 0;
    }

    private static async Task<int> WorkspaceContextPackRevokeAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--grant-id");
        var grantId = options.Required("--grant-id");
        if (!Guid.TryParseExact(grantId, "N", out _))
        {
            return Usage();
        }

        Console.Write("Type REVOKE to withdraw this workspace context-pack grant: ");
        if (!string.Equals(Console.ReadLine(), "REVOKE", StringComparison.Ordinal))
        {
            Console.WriteLine("CANCELLED; grant unchanged");
            return 3;
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceContextPackGrantRevokeOperation,
                GrantId: grantId)).ConfigureAwait(false);
        if (!result.Success ||
            !HasStatus(result.Reply, "workspace_context_pack_grant_revoked") ||
            !result.Reply.TryGetProperty("grantId", out var revokedGrantId))
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"WORKSPACE CONTEXT PACK GRANT revoked id={revokedGrantId.GetString()}");
        return 0;
    }

    private static async Task<int> WorkspaceFolderRequestAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--folder-id", "--purpose");
        var agentPipe = PipeName(options, "--agent-pipe");
        var folderId = options.Required("--folder-id");
        var purpose = options.Required("--purpose");
        if (!ServiceSettingsLoader.IsSafeIdentifier(folderId))
        {
            return Usage();
        }

        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.AgentWorkspaceFolderRequestSubmitOperation,
                WorkspaceFolderId: folderId,
                WorkspaceFolderRequestPurpose: purpose)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_folder_request_submitted") ||
            !result.Reply.TryGetProperty("requestId", out var requestId) ||
            requestId.ValueKind != JsonValueKind.String ||
            !result.Reply.TryGetProperty("workspaceFolderRequestStatus", out var status) ||
            status.GetString() != WorkspaceFolderAccessRequestAuthority.PendingStatus)
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"WORKSPACE REQUEST submitted id={requestId.GetString()} status=pending; receipt only, no access granted");
        return 0;
    }

    private static async Task<int> WorkspaceRequestStatusAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--request-id");
        var agentPipe = PipeName(options, "--agent-pipe");
        var requestId = options.Required("--request-id");
        if (!Guid.TryParseExact(requestId, "N", out _))
        {
            return Usage();
        }

        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.AgentWorkspaceFolderRequestStatusOperation,
                RequestId: requestId)).ConfigureAwait(false);
        if (!result.Success ||
            !result.Reply.TryGetProperty("workspaceFolderRequestStatus", out var status) ||
            status.ValueKind != JsonValueKind.String ||
            status.GetString() is not (WorkspaceFolderAccessRequestAuthority.PendingStatus or
                WorkspaceFolderAccessRequestAuthority.ResolvedStatus))
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"WORKSPACE REQUEST id={requestId} status={status.GetString()}");
        return 0;
    }

    private static async Task<int> WorkspaceFolderRequestsAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceFolderRequestListOperation)).ConfigureAwait(false);
        if (!result.Success ||
            !HasStatus(result.Reply, "workspace_folder_requests") ||
            !result.Reply.TryGetProperty("workspaceFolderRequests", out var requests) ||
            requests.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 3;
        }

        foreach (var request in requests.EnumerateArray())
        {
            Console.WriteLine(
                $"WORKSPACE REQUEST id={JsonValueText(request, "requestId")} folder={JsonValueText(request, "workspaceFolderId")} " +
                $"status={JsonValueText(request, "status")} submittedUtc={JsonValueText(request, "createdAtUtc")} purpose={JsonValueText(request, "purpose")}");
        }

        Console.WriteLine($"WORKSPACE REQUESTS count={requests.GetArrayLength()}");
        return 0;
    }

    private static async Task<int> WorkspaceFolderRequestResolveAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--request-id");
        var requestId = options.Required("--request-id");
        if (!Guid.TryParseExact(requestId, "N", out _))
        {
            return Usage();
        }

        Console.Write("Type RESOLVE to record owner review only; no workspace grant will be issued: ");
        if (!string.Equals(Console.ReadLine(), "RESOLVE", StringComparison.Ordinal))
        {
            Console.WriteLine("CANCELLED; request unchanged");
            return 3;
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceFolderRequestResolveOperation,
                RequestId: requestId)).ConfigureAwait(false);
        if (!result.Success ||
            !HasStatus(result.Reply, "workspace_folder_request_resolved") ||
            !result.Reply.TryGetProperty("workspaceFolderRequestStatus", out var status) ||
            status.GetString() != WorkspaceFolderAccessRequestAuthority.ResolvedStatus)
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"WORKSPACE REQUEST reviewed id={requestId}; no grant created");
        return 0;
    }

    private static async Task<int> WorkspaceAgentRecallPreviewAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--selection-json", "--expires-at-utc");
        var selectionText = options.Required("--selection-json");
        if (selectionText.Length is 0 or > 256 * 1024)
        {
            return Usage();
        }

        WorkspaceAgentRecallSelection? selection;
        try
        {
            selection = JsonSerializer.Deserialize<WorkspaceAgentRecallSelection>(selectionText, InputJsonOptions);
        }
        catch (JsonException)
        {
            return Usage();
        }

        var expiryText = options.Required("--expires-at-utc");
        if (selection is null ||
            (!expiryText.EndsWith('Z') && !expiryText.EndsWith("+00:00", StringComparison.Ordinal)) ||
            !DateTimeOffset.TryParse(expiryText, CultureInfo.InvariantCulture, DateTimeStyles.None, out var expiresAtUtc) ||
            expiresAtUtc.Offset != TimeSpan.Zero)
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceAgentRecallGrantPreviewOperation,
                ExpiresAtUtc: expiresAtUtc,
                WorkspaceAgentRecallSelection: selection)).ConfigureAwait(false);
        if (!result.Success ||
            !HasStatus(result.Reply, "workspace_agent_recall_grant_preview") ||
            !result.Reply.TryGetProperty("workspaceAgentRecallGrantPreview", out var preview) ||
            preview.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine(JsonSerializer.Serialize(preview, JsonOptions));
        return 0;
    }

    private static async Task<int> WorkspaceAgentRecallApproveAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--preview-id", "--handoff-file");
        var previewId = options.Required("--preview-id");
        if (!Guid.TryParseExact(previewId, "N", out _))
        {
            return Usage();
        }

        Console.Write("Type APPROVE to issue this exact workspace.agent.recall scope: ");
        if (!string.Equals(Console.ReadLine(), "APPROVE", StringComparison.Ordinal))
        {
            Console.WriteLine("CANCELLED; no workspace agent-recall grant issued");
            return 3;
        }

        OwnerTokenHandoff handoff;
        try
        {
            handoff = OwnerTokenHandoff.Create(options.Required("--handoff-file"));
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or Win32Exception)
        {
            Console.Error.WriteLine("ERROR handoff_destination_unavailable");
            return 3;
        }

        using (handoff)
        {
            var result = await InvokeOwnerAsync(ControlPipe(options),
                new ServiceRequest(
                    ServiceRequestHandler.CurrentProtocolVersion,
                    ServiceRequestHandler.OwnerWorkspaceAgentRecallGrantIssueOperation,
                    PreviewId: previewId)).ConfigureAwait(false);
            if (!result.Success ||
                !HasStatus(result.Reply, "workspace_agent_recall_grant_issued") ||
                !result.Reply.TryGetProperty("grantId", out var grantId) ||
                grantId.ValueKind != JsonValueKind.String ||
                !result.Reply.TryGetProperty("token", out var token) ||
                token.ValueKind != JsonValueKind.String)
            {
                WriteServiceError(result);
                return 3;
            }

            try
            {
                handoff.WriteToken(token.GetString() ?? string.Empty);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or Win32Exception)
            {
                Console.Error.WriteLine("ERROR token_handoff_failed");
                return 4;
            }

            Console.WriteLine(
                $"WORKSPACE AGENT RECALL GRANT issued id={grantId.GetString()}; owner-only token handoff={handoff.Path}; token redacted");
            return 0;
        }
    }

    private static async Task<int> WorkspaceAgentRecallRejectAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--preview-id");
        var previewId = options.Required("--preview-id");
        if (!Guid.TryParseExact(previewId, "N", out _))
        {
            return Usage();
        }

        Console.Write("Type REJECT to decline this workspace.agent.recall scope: ");
        if (!string.Equals(Console.ReadLine(), "REJECT", StringComparison.Ordinal))
        {
            Console.WriteLine("CANCELLED; preview remains pending until expiry");
            return 3;
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceAgentRecallGrantRejectOperation,
                PreviewId: previewId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_agent_recall_grant_rejected"))
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"WORKSPACE AGENT RECALL GRANT rejected preview={previewId}; no grant created");
        return 0;
    }

    private static async Task<int> WorkspaceAgentRecallGrantsAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceAgentRecallGrantListOperation)).ConfigureAwait(false);
        if (!result.Success ||
            !HasStatus(result.Reply, "workspace_agent_recall_grants") ||
            !result.Reply.TryGetProperty("workspaceAgentRecallGrants", out var grants) ||
            grants.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 3;
        }

        foreach (var grant in grants.EnumerateArray())
        {
            Console.WriteLine(JsonSerializer.Serialize(grant, JsonOptions));
        }

        Console.WriteLine($"WORKSPACE AGENT RECALL GRANTS count={grants.GetArrayLength()}");
        return 0;
    }

    private static async Task<int> WorkspaceAgentRecallRevokeAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--grant-id");
        var grantId = options.Required("--grant-id");
        if (!Guid.TryParseExact(grantId, "N", out _))
        {
            return Usage();
        }

        Console.Write("Type REVOKE to withdraw this workspace.agent.recall grant: ");
        if (!string.Equals(Console.ReadLine(), "REVOKE", StringComparison.Ordinal))
        {
            Console.WriteLine("CANCELLED; grant unchanged");
            return 3;
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspaceAgentRecallGrantRevokeOperation,
                GrantId: grantId)).ConfigureAwait(false);
        if (!result.Success ||
            !HasStatus(result.Reply, "workspace_agent_recall_grant_revoked") ||
            !result.Reply.TryGetProperty("grantId", out var revokedGrantId))
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"WORKSPACE AGENT RECALL GRANT revoked id={revokedGrantId.GetString()}");
        return 0;
    }

    private static async Task<int> AgentWorkspaceRecallAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--session-file", "--operation", "--query", "--offset", "--limit");
        var agentPipe = PipeName(options, "--agent-pipe");
        var sessionPath = options.Required("--session-file");
        var operation = options.Required("--operation");
        var query = options.Optional("--query");
        var offsetText = options.Optional("--offset");
        var limitText = options.Optional("--limit");
        var isHybrid = string.Equals(operation, WorkspaceAgentRecallGrantAuthority.HybridSearchOperation, StringComparison.Ordinal);
        if (operation is not (WorkspaceAgentRecallGrantAuthority.CognitiveAnnotationReadOperation or
                WorkspaceAgentRecallGrantAuthority.HybridSearchOperation or
                WorkspaceAgentRecallGrantAuthority.RelationRecallOperation) ||
            (isHybrid != (query is not null)) ||
            (query is { } searchText &&
                (string.IsNullOrWhiteSpace(searchText) ||
                 searchText.Length > WorkspaceAgentRecallService.MaximumHybridQueryChars ||
                 searchText.Any(char.IsControl))))
        {
            return RefuseAgentRecallRequest();
        }

        int? offset = null;
        if (offsetText is not null)
        {
            if (!int.TryParse(offsetText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedOffset) ||
                parsedOffset is < 0 or > 10_000)
            {
                return RefuseAgentRecallRequest();
            }

            offset = parsedOffset;
        }

        int? limit = null;
        if (limitText is not null)
        {
            if (!int.TryParse(limitText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedLimit) ||
                parsedLimit is < 1 or > WorkspaceAgentRecallService.MaximumHybridLimit)
            {
                return RefuseAgentRecallRequest();
            }

            limit = parsedLimit;
        }

        if (!isHybrid && (offset is not null || limit is not null))
        {
            return RefuseAgentRecallRequest();
        }

        string sessionToken;
        try
        {
            sessionToken = AgentSessionFile.Read(sessionPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR session_unreadable");
            return 3;
        }

        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.AgentWorkspaceAgentRecallReadOperation,
                SessionToken: sessionToken,
                WorkspaceAgentRecallOperation: operation,
                WorkspaceAgentRecallQuery: query,
                WorkspaceAgentRecallOffset: offset,
                WorkspaceAgentRecallLimit: limit)).ConfigureAwait(false);
        if (!result.Success ||
            !result.Reply.TryGetProperty("workspaceAgentRecall", out var recall) ||
            recall.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine(JsonSerializer.Serialize(recall, JsonOptions));
        return 0;
    }

    /// <summary>
    /// One refusal of an agent-supplied workspace recall request.
    /// <para>
    /// The operation selector, its query and its page are request values the
    /// D111 grant evaluates, not owner CLI usage: a client that sends an
    /// operation outside the fixed three-operation recall subset, or a page
    /// shape the service refuses, must read the service's own denial code and
    /// never the owner help text. The service answers every refused recall read
    /// with this same opaque code, so the refusal reveals no valid operation
    /// name, grant or record and serves nothing.
    /// </para>
    /// </summary>
    private static int RefuseAgentRecallRequest()
    {
        Console.Error.WriteLine("ERROR resource_unavailable");
        if (OwnerGuidance.TryGetForCode("resource_unavailable", out var guidance))
        {
            Console.Error.WriteLine("HINT " + guidance);
        }

        return 3;
    }

    private static async Task<int> AgentContextPackAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--session-file", "--budget-bytes");
        var agentPipe = PipeName(options, "--agent-pipe");
        var sessionPath = options.Required("--session-file");
        if (!int.TryParse(options.Required("--budget-bytes"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var budgetBytes) ||
            budgetBytes is < 1 or > WorkspaceContextPackService.MaximumBudgetBytes)
        {
            return Usage();
        }

        string sessionToken;
        try
        {
            sessionToken = AgentSessionFile.Read(sessionPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR session_unreadable");
            return 3;
        }

        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.AgentWorkspaceContextPackReadOperation,
                SessionToken: sessionToken,
                WorkspaceContextPackBudgetBytes: budgetBytes)).ConfigureAwait(false);
        if (!result.Success ||
            !result.Reply.TryGetProperty("workspaceContextPack", out var pack) ||
            pack.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine(JsonSerializer.Serialize(pack, JsonOptions));
        return 0;
    }

    private static bool TryGetWorkspaceFolderGrantPreview(JsonElement reply, out JsonElement preview)
    {
        if (HasStatus(reply, "workspace_folder_grant_preview") &&
            reply.TryGetProperty("workspaceFolderGrantPreview", out preview) &&
            preview.ValueKind == JsonValueKind.Object)
        {
            return true;
        }

        preview = default;
        return false;
    }

    private static void PrintWorkspaceFolderGrantPreview(JsonElement preview)
    {
        Console.WriteLine(
            $"WORKSPACE FOLDER PREVIEW id={JsonValueText(preview, "previewId")} workspace={JsonValueText(preview, "workspaceId")} " +
            $"folder={JsonValueText(preview, "folderId")} treeRevision={JsonValueText(preview, "treeRevision")} " +
            $"policyGeneration={JsonValueText(preview, "policyGeneration")} expiresUtc={JsonValueText(preview, "expiresAtUtc")} " +
            $"previewExpiresUtc={JsonValueText(preview, "previewExpiresAtUtc")}");

        if (preview.TryGetProperty("folderIds", out var folders) && folders.ValueKind == JsonValueKind.Array)
        {
            foreach (var folder in folders.EnumerateArray())
            {
                Console.WriteLine($"FOLDER id={folder.GetString()}");
            }
        }

        if (preview.TryGetProperty("members", out var members) && members.ValueKind == JsonValueKind.Array)
        {
            foreach (var member in members.EnumerateArray())
            {
                Console.WriteLine(
                    $"MEMBER file={JsonValueText(member, "fileId")} revision={JsonValueText(member, "contentRevision")} " +
                    $"length={JsonValueText(member, "length")} sha256={JsonValueText(member, "sha256")}");
            }
        }

        if (preview.TryGetProperty("excludedFolderIds", out var exclusions) && exclusions.ValueKind == JsonValueKind.Array)
        {
            foreach (var exclusion in exclusions.EnumerateArray())
            {
                Console.WriteLine($"EXCLUDED FOLDER id={exclusion.GetString()}");
            }
        }

        Console.WriteLine(
            $"EXCLUDED counts folders={JsonValueText(preview, "excludedFolderCount")} files={JsonValueText(preview, "excludedFileCount")}");
        if (preview.TryGetProperty("operations", out var operations) && operations.ValueKind == JsonValueKind.Array)
        {
            Console.WriteLine("operations=" + string.Join(",", operations.EnumerateArray().Select(value => value.GetString())));
        }

        if (preview.TryGetProperty("egress", out var egress) && egress.ValueKind == JsonValueKind.Object)
        {
            Console.WriteLine(
                $"egress={JsonValueText(egress, "provider")}/{JsonValueText(egress, "model")} " +
                $"maxCostUsd={JsonValueText(egress, "maximumCostUsd")}");
        }
        else
        {
            Console.WriteLine("egress=none");
        }

        Console.WriteLine("snapshot=frozen; pinned revisions are served unchanged; revision advances are marked stale");
        Console.WriteLine("updates=members moved out or deleted lose access; new, copied, moved-in, restored, or revised content requires a fresh owner preview");
        Console.WriteLine("boundaries=no catalog publication; no source enrollment; no provider call; no per-file approval");
    }

    private static void PrintWorkspaceFolderGrantSummary(JsonElement grant)
    {
        Console.WriteLine(
            $"WORKSPACE GRANT id={JsonValueText(grant, "grantId")} folder={JsonValueText(grant, "folderId")} " +
            $"treeRevision={JsonValueText(grant, "approvedTreeRevision")} policyGeneration={JsonValueText(grant, "policyGeneration")} " +
            $"expiresUtc={JsonValueText(grant, "expiresAtUtc")} revokedUtc={OptionalText(grant, "revokedAtUtc")}");
        if (grant.TryGetProperty("operations", out var operations) && operations.ValueKind == JsonValueKind.Array)
        {
            Console.WriteLine("operations=" + string.Join(",", operations.EnumerateArray().Select(value => value.GetString())));
        }

        if (grant.TryGetProperty("members", out var members) && members.ValueKind == JsonValueKind.Array)
        {
            foreach (var member in members.EnumerateArray())
            {
                var currentRevision = member.TryGetProperty("currentRevision", out var current) &&
                    current.ValueKind == JsonValueKind.Number
                    ? current.GetInt64().ToString(CultureInfo.InvariantCulture)
                    : "unavailable";
                Console.WriteLine(
                    $"MEMBER file={JsonValueText(member, "fileId")} pinnedRevision={JsonValueText(member, "pinnedRevision")} " +
                    $"currentRevision={currentRevision} length={JsonValueText(member, "length")} " +
                    $"sha256={JsonValueText(member, "sha256")} stale={JsonValueText(member, "stale")} " +
                    $"available={JsonValueText(member, "available")}");
            }
        }

        if (grant.TryGetProperty("excludedFolderIds", out var exclusions) && exclusions.ValueKind == JsonValueKind.Array)
        {
            foreach (var exclusion in exclusions.EnumerateArray())
            {
                Console.WriteLine($"EXCLUDED FOLDER id={exclusion.GetString()}");
            }
        }

        if (grant.TryGetProperty("egress", out var egress) && egress.ValueKind == JsonValueKind.Object)
        {
            Console.WriteLine(
                $"egress={JsonValueText(egress, "provider")}/{JsonValueText(egress, "model")} " +
                $"maxCostUsd={JsonValueText(egress, "maximumCostUsd")}");
        }
        else
        {
            Console.WriteLine("egress=none");
        }
    }


    private static async Task<int> SetCollectionAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--collection-id", "--resource-ids");
        var collectionId = options.Required("--collection-id");
        var resourceIds = ParseIdentifiers(options.Required("--resource-ids"));
        if (!ServiceSettingsLoader.IsSafeIdentifier(collectionId) ||
            resourceIds is null || resourceIds.Any(resourceId => !ServiceSettingsLoader.IsSafeIdentifier(resourceId)))
        {
            return Usage();
        }

        Console.WriteLine($"COLLECTION SET PREVIEW id={collectionId} resourceIds={string.Join(",", resourceIds)}");
        Console.Write("Type SET to save this exact membership: ");
        if (!string.Equals(Console.ReadLine(), "SET", StringComparison.Ordinal))
        {
            Console.WriteLine("CANCELLED; collection membership unchanged");
            return 3;
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerScopeCollectionSetOperation,
                ResourceIds: resourceIds,
                CollectionId: collectionId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "collection_set") ||
            !result.Reply.TryGetProperty("scopeCollections", out var collections) ||
            collections.ValueKind != JsonValueKind.Array || collections.GetArrayLength() != 1)
        {
            WriteServiceError(result);
            return 3;
        }

        var collection = collections[0];
        var savedIds = collection.TryGetProperty("resourceIds", out var members) && members.ValueKind == JsonValueKind.Array
            ? string.Join(",", members.EnumerateArray().Select(value => value.GetString()))
            : string.Empty;
        Console.WriteLine($"COLLECTION set id={collectionId} resourceIds={savedIds}");
        return 0;
    }

    private static async Task<int> ListCollectionsAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerScopeCollectionListOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "scope_collections") ||
            !result.Reply.TryGetProperty("scopeCollections", out var collections) ||
            collections.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 3;
        }

        foreach (var collection in collections.EnumerateArray())
        {
            var id = JsonValueText(collection, "collectionId");
            var resourceIds = collection.TryGetProperty("resourceIds", out var members) && members.ValueKind == JsonValueKind.Array
                ? string.Join(",", members.EnumerateArray().Select(value => value.GetString()))
                : string.Empty;
            Console.WriteLine($"COLLECTION id={id} resourceIds={resourceIds}");
        }

        Console.WriteLine($"COLLECTIONS count={collections.GetArrayLength()}");
        return 0;
    }

    private static async Task<int> CatalogPreviewAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--catalog-id", "--label", "--description", "--resource-id");
        var catalogId = options.Required("--catalog-id");
        var label = options.Required("--label");
        var description = options.Required("--description");
        var resourceId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(catalogId) || !ServiceSettingsLoader.IsSafeIdentifier(resourceId))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerCatalogPreviewOperation,
                ResourceId: resourceId, CatalogId: catalogId, Label: label, Description: description)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "catalog_preview") ||
            !result.Reply.TryGetProperty("catalogPreview", out var preview) ||
            preview.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"CATALOG PREVIEW id={JsonValueText(preview, "catalogId")} label={JsonValueText(preview, "label")} description={JsonValueText(preview, "description")}");
        Console.WriteLine($"maps resource={JsonValueText(preview, "resourceId")} revision={JsonValueText(preview, "resourceRevision")} (private mapping stays encrypted; explicit owner text only)");
        return 0;
    }

    private static async Task<int> CatalogPublishAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--catalog-id", "--label", "--description", "--resource-id");
        var catalogId = options.Required("--catalog-id");
        var label = options.Required("--label");
        var description = options.Required("--description");
        var resourceId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(catalogId) || !ServiceSettingsLoader.IsSafeIdentifier(resourceId))
        {
            return Usage();
        }

        Console.WriteLine($"CATALOG PUBLISH PREVIEW id={catalogId} label={label} description={description} resource={resourceId}");
        Console.WriteLine("Only the exact label/description above will be public; the private resource mapping stays encrypted.");
        Console.Write("Type PUBLISH to approve this exact public metadata: ");
        if (!string.Equals(Console.ReadLine(), "PUBLISH", StringComparison.Ordinal))
        {
            Console.WriteLine("CANCELLED; catalog unchanged");
            return 3;
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerCatalogPublishOperation,
                ResourceId: resourceId, CatalogId: catalogId, Label: label, Description: description)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "catalog_published") ||
            !result.Reply.TryGetProperty("catalogId", out var published) ||
            published.ValueKind != JsonValueKind.String)
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"CATALOG published id={published.GetString()}");
        return 0;
    }

    private static async Task<int> CatalogListAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerCatalogListOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "catalog_entries") ||
            !result.Reply.TryGetProperty("catalogEntries", out var entries) ||
            entries.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 3;
        }

        foreach (var entry in entries.EnumerateArray())
        {
            Console.WriteLine($"CATALOG id={JsonValueText(entry, "catalogId")} label={JsonValueText(entry, "label")} description={JsonValueText(entry, "description")} resource={JsonValueText(entry, "resourceId")} revision={JsonValueText(entry, "revision")}");
        }

        Console.WriteLine($"CATALOG count={entries.GetArrayLength()}");
        return 0;
    }

    private static async Task<int> CatalogWithdrawAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--catalog-id");
        var catalogId = options.Required("--catalog-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(catalogId))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerCatalogWithdrawOperation,
                CatalogId: catalogId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "catalog_withdrawn"))
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"CATALOG withdrawn id={catalogId}; future discovery serves no_match (already delivered copies cannot be recalled)");
        return 0;
    }

    private static async Task<int> CatalogQueryAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--query");
        var agentPipe = PipeName(options, "--agent-pipe");
        var query = options.Required("--query");
        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.CatalogQueryOperation,
                Query: query)).ConfigureAwait(false);
        if (!result.Success)
        {
            WriteServiceError(result);
            return 3;
        }

        PrintDiscovery(result.Reply);
        return HasStatus(result.Reply, "catalog") ? 0 : 3;
    }

    private static async Task<int> AgentCatalogListAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe");
        var agentPipe = PipeName(options, "--agent-pipe");
        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.CatalogListOperation)).ConfigureAwait(false);
        if (!result.Success)
        {
            WriteServiceError(result);
            return 3;
        }

        PrintDiscovery(result.Reply);
        return HasStatus(result.Reply, "catalog") ? 0 : 3;
    }

    private static void PrintDiscovery(JsonElement reply)
    {
        if (!reply.TryGetProperty("publishedCatalog", out var entries) || entries.ValueKind != JsonValueKind.Array)
        {
            Console.WriteLine("CATALOG no_match");
            return;
        }

        foreach (var entry in entries.EnumerateArray())
        {
            Console.WriteLine($"CATALOG id={JsonValueText(entry, "catalogId")} label={JsonValueText(entry, "label")} description={JsonValueText(entry, "description")}");
        }

        Console.WriteLine(entries.GetArrayLength() == 0 ? "CATALOG no_match" : $"CATALOG count={entries.GetArrayLength()}");
    }

    private static async Task<int> SubmitAccessRequestAsync(CommandOptions options)
    {
        options.RequireOnly(
            "--agent-pipe", "--catalog-ids", "--purpose", "--agent-id", "--agent-context",
            "--provider", "--model", "--disclosure-context", "--operations");
        // S4-T1 T1-scope request path: only catalog IDs and purpose are
        // mandatory (matching the MCP tool contract). Declared provider and
        // model context travels when supplied so explicit provider-context
        // egress consent stays visible end to end; absent fields stay absent.
        var agentPipe = PipeName(options, "--agent-pipe");
        var catalogIds = ParseIdentifiers(options.Required("--catalog-ids"));
        var purpose = options.Required("--purpose");
        var operations = ParseOperations(options.Optional("--operations"));
        if (catalogIds is null)
        {
            return Usage();
        }

        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.AgentAccessRequestOperation,
                CatalogIds: catalogIds,
                Purpose: purpose,
                AgentId: options.Optional("--agent-id"),
                AgentContext: options.Optional("--agent-context"),
                Provider: options.Optional("--provider"),
                Model: options.Optional("--model"),
                DisclosureContext: options.Optional("--disclosure-context"),
                Operations: operations)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "access_requested") ||
            !result.Reply.TryGetProperty("requestId", out var requestId) ||
            requestId.ValueKind != JsonValueKind.String)
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"REQUEST submitted id={requestId.GetString()}; opaque receipt only");
        return 0;
    }

    private static async Task<int> AccessRequestStatusAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--request-id");
        var agentPipe = PipeName(options, "--agent-pipe");
        var requestId = options.Required("--request-id");
        if (!Guid.TryParseExact(requestId, "N", out _))
        {
            return Usage();
        }

        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.AgentAccessRequestStatusOperation,
                RequestId: requestId)).ConfigureAwait(false);
        if (!result.Success)
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"REQUEST status={JsonValueText(result.Reply, "status")} id={requestId}");
        return HasStatus(result.Reply, "access_request_pending") ||
            HasStatus(result.Reply, "access_request_approved") ||
            HasStatus(result.Reply, "access_request_rejected") ? 0 : 3;
    }

    private static async Task<int> ListAccessRequestsAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerAccessRequestListOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "access_requests") ||
            !result.Reply.TryGetProperty("accessRequests", out var requests) ||
            requests.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 3;
        }

        foreach (var request in requests.EnumerateArray())
        {
            PrintAccessRequest(request);
        }

        Console.WriteLine($"REQUESTS count={requests.GetArrayLength()}");
        return 0;
    }

    private static async Task<int> PreviewAccessRequestAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--request-id");
        var requestId = options.Required("--request-id");
        if (!Guid.TryParseExact(requestId, "N", out _))
        {
            return Usage();
        }

        if (Console.IsOutputRedirected)
        {
            Console.Error.WriteLine("ERROR preview_redirect_denied: request bodies may only be reviewed on an attached owner console, never through redirected output");
            return 3;
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerAccessRequestPreviewOperation,
                RequestId: requestId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "access_request_preview") ||
            !result.Reply.TryGetProperty("accessRequestPreview", out var preview) ||
            preview.ValueKind != JsonValueKind.Object ||
            !result.Reply.TryGetProperty("contentBase64", out var bodies) ||
            bodies.ValueKind != JsonValueKind.String)
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"REQUEST PREVIEW id={JsonValueText(preview, "requestId")} preview={JsonValueText(preview, "previewId")} status=pending");
        if (preview.TryGetProperty("catalogIds", out var catalogIds) && catalogIds.ValueKind == JsonValueKind.Array)
        {
            Console.WriteLine("catalogs=" + string.Join(",", catalogIds.EnumerateArray().Select(value => value.GetString())));
        }

        if (preview.TryGetProperty("resources", out var resources) && resources.ValueKind == JsonValueKind.Array)
        {
            PrintResources("source", resources);
        }

        if (preview.TryGetProperty("operations", out var previewOperations) && previewOperations.ValueKind == JsonValueKind.Array)
        {
            Console.WriteLine("operations=" + string.Join(",", previewOperations.EnumerateArray().Select(value => value.GetString())));
        }

        Console.WriteLine($"purpose={JsonValueText(preview, "purpose")}");
        Console.WriteLine($"agent={JsonValueText(preview, "agentId")} context={JsonValueText(preview, "agentContext")}");
        Console.WriteLine($"disclosure provider={JsonValueText(preview, "provider")} model={JsonValueText(preview, "model")} context={JsonValueText(preview, "disclosureContext")}");
        try
        {
            var decoded = Convert.FromBase64String(bodies.GetString() ?? string.Empty);
            Dictionary<string, string>? contents;
            try
            {
                contents = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(decoded);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(decoded);
            }

            if (contents is null)
            {
                Console.Error.WriteLine("ERROR request_unavailable");
                return 3;
            }

            Console.WriteLine("preview bodies shown once on this attached owner console only; nothing is written to disk and redirected output is refused");
            foreach (var entry in contents.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                var body = Convert.FromBase64String(entry.Value);
                string text;
                try
                {
                    text = Encoding.UTF8.GetString(body);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(body);
                }

                Console.WriteLine($"--- preview body resource={entry.Key} ---");
                Console.WriteLine(text);
                Console.WriteLine($"--- end preview body resource={entry.Key} ---");
            }
        }
        catch (Exception ex) when (ex is FormatException or System.Text.Json.JsonException)
        {
            Console.Error.WriteLine("ERROR request_unavailable");
            return 3;
        }

        return 0;
    }

    private static async Task<int> ApproveAccessRequestAsync(CommandOptions options)
    {
        options.RequireOnly(
            "--control-pipe", "--request-id", "--preview-id", "--resource-ids", "--operations",
            "--destination-resource-ids", "--expires-at-utc", "--provider", "--model", "--max-cost-usd", "--handoff-file");
        var controlPipe = ControlPipe(options);
        var requestId = options.Required("--request-id");
        var previewId = options.Required("--preview-id");
        if (!Guid.TryParseExact(requestId, "N", out _) || !Guid.TryParseExact(previewId, "N", out _))
        {
            return Usage();
        }

        var resourceIds = ParseIdentifiers(options.Optional("--resource-ids"));
        var operations = ParseOperations(options.Optional("--operations"));
        var destinationIds = ParseIdentifiers(options.Optional("--destination-resource-ids"));
        if ((resourceIds is not null && resourceIds.Any(value => !ServiceSettingsLoader.IsSafeIdentifier(value))) ||
            (destinationIds is not null && destinationIds.Any(value => !ServiceSettingsLoader.IsSafeIdentifier(value))))
        {
            return Usage();
        }

        var expiryText = options.Required("--expires-at-utc");
        var hasExplicitUtcSuffix = expiryText.EndsWith('Z') ||
            expiryText.EndsWith("+00:00", StringComparison.Ordinal);
        if (!hasExplicitUtcSuffix ||
            !DateTimeOffset.TryParse(expiryText, CultureInfo.InvariantCulture, DateTimeStyles.None, out var expiresAtUtc) ||
            expiresAtUtc.Offset != TimeSpan.Zero)
        {
            return Usage();
        }

        var provider = options.Optional("--provider");
        var model = options.Optional("--model");
        decimal? maximumCostUsd = null;
        if (options.Optional("--max-cost-usd") is { } costText)
        {
            if (!decimal.TryParse(costText, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedCost))
            {
                return Usage();
            }

            maximumCostUsd = parsedCost;
        }

        Console.WriteLine($"REQUEST APPROVE PREVIEW request={requestId} preview={previewId} (this explicit owner confirmation binds the shown snapshot)");
        Console.Write("Type APPROVE to mint only this narrowed exact scope: ");
        if (!string.Equals(Console.ReadLine(), "APPROVE", StringComparison.Ordinal))
        {
            Console.WriteLine("CANCELLED; no token issued");
            return 3;
        }

        OwnerTokenHandoff handoff;
        try
        {
            handoff = OwnerTokenHandoff.Create(options.Required("--handoff-file"));
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or Win32Exception)
        {
            Console.Error.WriteLine("ERROR handoff_destination_unavailable");
            return 3;
        }

        using (handoff)
        {
            var issueResult = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(
                    ServiceRequestHandler.CurrentProtocolVersion,
                    ServiceRequestHandler.OwnerAccessRequestApproveOperation,
                    ResourceIds: resourceIds,
                    Operations: operations,
                    DestinationResourceIds: destinationIds,
                    ExpiresAtUtc: expiresAtUtc,
                    Provider: provider,
                    Model: model,
                    MaximumCostUsd: maximumCostUsd,
                    PreviewId: previewId,
                    RequestId: requestId)).ConfigureAwait(false);
            if (!issueResult.Success || !HasStatus(issueResult.Reply, "access_request_approved") ||
                !issueResult.Reply.TryGetProperty("grantId", out var grantId) ||
                grantId.ValueKind != JsonValueKind.String ||
                !issueResult.Reply.TryGetProperty("token", out var token) ||
                token.ValueKind != JsonValueKind.String)
            {
                WriteServiceError(issueResult);
                return 3;
            }

            try
            {
                handoff.WriteToken(token.GetString() ?? string.Empty);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or Win32Exception)
            {
                Console.Error.WriteLine("ERROR token_handoff_failed");
                return 4;
            }

            Console.WriteLine($"REQUEST approved id={requestId} grant={grantId.GetString()}; owner-only token handoff={handoff.Path}; token redacted");
            return 0;
        }
    }

    private static async Task<int> RejectAccessRequestAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--request-id");
        var requestId = options.Required("--request-id");
        if (!Guid.TryParseExact(requestId, "N", out _))
        {
            return Usage();
        }

        Console.WriteLine($"REQUEST REJECT PREVIEW id={requestId} (no grant will be created)");
        Console.Write("Type REJECT to decline this request: ");
        if (!string.Equals(Console.ReadLine(), "REJECT", StringComparison.Ordinal))
        {
            Console.WriteLine("CANCELLED; request remains pending");
            return 3;
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerAccessRequestRejectOperation,
                RequestId: requestId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "access_request_rejected"))
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"REQUEST rejected id={requestId}; no grant created");
        return 0;
    }

    private static void PrintAccessRequest(JsonElement request)
    {
        Console.WriteLine($"REQUEST id={JsonValueText(request, "requestId")} status={JsonValueText(request, "status")} purpose={JsonValueText(request, "purpose")}");
        if (request.TryGetProperty("catalogIds", out var catalogIds) && catalogIds.ValueKind == JsonValueKind.Array)
        {
            Console.WriteLine("catalogs=" + string.Join(",", catalogIds.EnumerateArray().Select(value => value.GetString())));
        }

        if (request.TryGetProperty("resolvedResources", out var resources) && resources.ValueKind == JsonValueKind.Array)
        {
            PrintResources("resolved", resources);
        }

        if (request.TryGetProperty("requestedOperations", out var operations) && operations.ValueKind == JsonValueKind.Array)
        {
            Console.WriteLine("operations=" + string.Join(",", operations.EnumerateArray().Select(value => value.GetString())));
        }

        Console.WriteLine($"agent={JsonValueText(request, "agentId")} context={JsonValueText(request, "agentContext")}");
        Console.WriteLine($"disclosure provider={JsonValueText(request, "provider")} model={JsonValueText(request, "model")} context={JsonValueText(request, "disclosureContext")}");
        Console.WriteLine($"grant={JsonValueText(request, "approvedGrantId")}");
    }


    private static string[]? ParseIdentifiers(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var identifiers = value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return identifiers.Length > 0 && identifiers.Distinct(StringComparer.Ordinal).Count() == identifiers.Length
            ? identifiers
            : throw new ArgumentException("Resource identifiers must be nonempty and unique.");
    }

    private static string[]? ParseOperations(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var operations = value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return operations.Length > 0 && operations.Distinct(StringComparer.Ordinal).Count() == operations.Length
            ? operations
            : throw new ArgumentException("Grant operations must be nonempty and unique.");
    }

    private static void PrintResources(string label, JsonElement resources)
    {
        foreach (var resource in resources.EnumerateArray())
        {
            Console.WriteLine(
                $"{label} resource={JsonValueText(resource, "resourceId")} zone={JsonValueText(resource, "zoneId")} revision={JsonValueText(resource, "revision")}");
        }
    }

    private static string JsonValueText(JsonElement value, string property) =>
        value.TryGetProperty(property, out var item) ? item.ToString() : "unknown";

    private static string JsonNumberText(JsonElement value, string property) =>
        value.ValueKind == JsonValueKind.Object &&
        value.TryGetProperty(property, out var item) &&
        item.ValueKind == JsonValueKind.Number
            ? item.GetInt64().ToString(CultureInfo.InvariantCulture)
            : "unknown";

    /// <summary>
    /// An optional field prints as a dash when the service reported none, so a
    /// missing error code never looks like an empty success.
    /// </summary>
    private static string DisplayText(JsonElement value, string property)
    {
        var text = JsonValueText(value, property);
        return string.IsNullOrEmpty(text) ? "-" : text;
    }

    /// <summary>
    /// Optional string fields (a question state that does not apply, a missing
    /// rationale, a supersession pointer) print as <c>none</c> instead of an
    /// empty value.
    /// </summary>
    private static string OptionalText(JsonElement value, string property)
    {
        if (!value.TryGetProperty(property, out var item) || item.ValueKind == JsonValueKind.Null)
        {
            return "none";
        }

        var text = item.ToString();
        return string.IsNullOrEmpty(text) ? "none" : text;
    }

    /// <summary>
    /// Boolean markers print in the wire's lowercase form so owner output and
    /// served JSON never disagree about a notification or acknowledgement.
    /// </summary>
    private static string JsonFlagText(JsonElement value, string property) =>
        value.TryGetProperty(property, out var item) && item.ValueKind == JsonValueKind.True ? "true"
        : value.TryGetProperty(property, out var falseItem) && falseItem.ValueKind == JsonValueKind.False ? "false"
        : "unknown";

    private static int Migrate(CommandOptions options)
    {
        options.RequireOnly("--config");
        var passphrase = ReadSecret("New vault passphrase: ");
        var confirmation = ReadSecret("Confirm vault passphrase: ");
        if (passphrase is null || confirmation is null)
        {
            Console.Error.WriteLine("ERROR credential_required");
            return 3;
        }

        if (passphrase.Length < 12 || !string.Equals(passphrase, confirmation, StringComparison.Ordinal))
        {
            Console.Error.WriteLine("ERROR passphrase_mismatch_or_too_short");
            return 3;
        }

        var migrated = LegacyVaultMigration.Migrate(options.Required("--config"), passphrase);
        Console.WriteLine((migrated.Resumed ? "MIGRATION resumed" : "MIGRATION encrypted") +
            $" resources={migrated.ResourceCount}; legacy private policy preserved={migrated.LegacyPolicyPreserved}; permissions changed=none");
        if (migrated.Resumed)
        {
            Console.WriteLine("RECOVERY KEY the interrupted cutover already showed the recovery key; it cannot be shown again, so keep the copy you saved.");
        }
        else
        {
            Console.WriteLine("RECOVERY KEY (save outside the vault; shown once): " + migrated.RecoveryCode);
        }
        if (migrated.CleanupWarning is not null)
        {
            Console.Error.WriteLine("WARNING " + migrated.CleanupWarning);
            return 4;
        }

        return 0;
    }

    private static string? ReadSecret(string prompt)
    {
        Console.Write(prompt);
        if (Console.IsInputRedirected)
        {
            var redirected = Console.ReadLine();
            return redirected is { Length: <= 4096 } ? redirected : null;
        }

        var buffer = new char[4096];
        var length = 0;
        var overflow = false;
        try
        {
            while (true)
            {
                var key = Console.ReadKey(intercept: true);
                if (key.Key == ConsoleKey.Enter)
                {
                    Console.WriteLine();
                    break;
                }

                if (key.Key == ConsoleKey.Backspace)
                {
                    if (length > 0)
                    {
                        buffer[--length] = '\0';
                    }

                    continue;
                }

                if (!char.IsControl(key.KeyChar))
                {
                    if (length < buffer.Length)
                    {
                        buffer[length++] = key.KeyChar;
                    }
                    else
                    {
                        overflow = true;
                    }
                }
            }

            return overflow || length == 0 ? null : new string(buffer, 0, length);
        }
        finally
        {
            Array.Clear(buffer);
        }
    }

    // S9-T3 friendly draft builders. Each builds the exact JSON the shared
    // domain codec reads, from owner-typed scalar options. Friendly fields
    // and the exact file form are mutually exclusive (both or neither is a
    // usage error); the service remains the only validator and its refusal
    // is printed verbatim with the owner next action.
    private static async Task<byte[]?> ReadMemoryDraftAsync(CommandOptions options)
    {
        var inputPath = options.Optional("--input-file");
        var hasFriendly = options.Optional("--body") is not null || options.Optional("--kind") is not null ||
            options.Optional("--author") is not null || options.Optional("--method") is not null ||
            options.Optional("--evidence") is not null || options.Optional("--level") is not null ||
            options.Optional("--title") is not null || options.Optional("--occurred-utc") is not null ||
            options.Optional("--project") is not null || options.Optional("--environment") is not null ||
            options.Optional("--version") is not null || options.Optional("--cite") is not null;
        if (inputPath is not null && hasFriendly)
        {
            return null;
        }

        if (inputPath is not null)
        {
            try
            {
                return await File.ReadAllBytesAsync(inputPath).ConfigureAwait(false);
            }
            catch (IOException)
            {
                return null;
            }
        }

        var body = options.Optional("--body");
        if (body is null)
        {
            return null;
        }

        return BuildMemoryDraftBytes(
            options.Optional("--kind"), options.Optional("--author"), options.Optional("--method"),
            options.Optional("--evidence"), options.Optional("--level"), options.Optional("--title"),
            body, options.Optional("--occurred-utc"), options.Optional("--project"),
            options.Optional("--environment"), options.Optional("--version"), options.Optional("--cite"));
    }

    private static byte[]? BuildMemoryDraftBytes(
        string? kind, string? author, string? method, string? evidence, string? level,
        string? title, string body, string? occurredUtc, string? project, string? environment,
        string? version, string? cite)
    {
        DateTimeOffset? occurred = null;
        if (occurredUtc is not null)
        {
            if (!DateTimeOffset.TryParse(occurredUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed) ||
                parsed.Offset != TimeSpan.Zero)
            {
                return null;
            }

            occurred = parsed;
        }

        var sources = ParseCiteList(cite);
        if (sources is null && cite is not null)
        {
            return null;
        }

        try
        {
            return System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
            {
                kind = kind ?? "claim",
                author = author ?? "user",
                creationMethod = method ?? "directWrite",
                evidence = evidence ?? "unverified",
                level = level ?? "l1",
                title = title,
                body = body,
                sources = sources ?? Array.Empty<object>(),
                occurredAtUtc = occurred,
                recordedAtUtc = DateTimeOffset.UtcNow,
                applicability = project is null && environment is null && version is null
                    ? null
                    : new { project = project, environment = environment, version = version }
            });
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static object[]? ParseCiteList(string? cite)
    {
        if (cite is null)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(cite))
        {
            return null;
        }

        var entries = cite.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (entries.Length == 0 || entries.Length > 32)
        {
            return null;
        }

        var list = new List<object>(entries.Length);
        foreach (var entry in entries)
        {
            var at = entry.IndexOf('@');
            if (at <= 0 || at == entry.Length - 1)
            {
                return null;
            }

            var id = entry[..at];
            var rest = entry[(at + 1)..];
            long? revision = null;
            long? start = null;
            long? end = null;
            var colon = rest.IndexOf(':');
            var revText = colon < 0 ? rest : rest[..colon];
            if (!long.TryParse(revText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var rev) || rev < 1)
            {
                return null;
            }

            revision = rev;
            if (colon >= 0)
            {
                var span = rest[(colon + 1)..];
                var dash = span.IndexOf('-');
                if (dash <= 0 || dash == span.Length - 1)
                {
                    return null;
                }

                if (!long.TryParse(span[..dash], NumberStyles.Integer, CultureInfo.InvariantCulture, out var s) ||
                    !long.TryParse(span[(dash + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var e))
                {
                    return null;
                }

                start = s;
                end = e;
            }

            if (!ServiceSettingsLoader.IsSafeIdentifier(id))
            {
                return null;
            }

            list.Add(new
            {
                sourceId = id,
                locator = (string?)null,
                availability = "unknown",
                sourceRevision = revision,
                span = start is null || end is null ? null : new { start = start, end = end }
            });
        }

        return list.ToArray();
    }

    private static async Task<byte[]?> ReadFeedbackDraftAsync(CommandOptions options)
    {
        var inputPath = options.Optional("--input-file");
        var hasFriendly = options.Optional("--target") is not null || options.Optional("--kind") is not null ||
            options.Optional("--note") is not null || options.Optional("--method") is not null;
        if (inputPath is not null && hasFriendly)
        {
            return null;
        }

        if (inputPath is not null)
        {
            try
            {
                return await File.ReadAllBytesAsync(inputPath).ConfigureAwait(false);
            }
            catch (IOException)
            {
                return null;
            }
        }

        var target = options.Optional("--target");
        var kind = options.Optional("--kind");
        if (target is null || kind is null)
        {
            return null;
        }

        string targetId = target;
        long targetRevision = 0;
        var at = target.IndexOf('@');
        if (at <= 0 || at == target.Length - 1 ||
            !long.TryParse(target[(at + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out targetRevision) ||
            targetRevision < 1)
        {
            return null;
        }

        targetId = target[..at];
        if (!ServiceSettingsLoader.IsSafeIdentifier(targetId))
        {
            return null;
        }

        try
        {
            return System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
            {
                targetResourceId = targetId,
                targetRevision = targetRevision,
                kind = kind,
                note = options.Optional("--note"),
                creationMethod = options.Optional("--method") ?? "directWrite"
            });
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static async Task<byte[]?> ReadSourceDraftAsync(CommandOptions options)
    {
        var inputPath = options.Optional("--input-file");
        var hasFriendly = options.Optional("--title") is not null || options.Optional("--locator") is not null ||
            options.Optional("--version") is not null || options.Optional("--availability") is not null ||
            options.Optional("--author") is not null || options.Optional("--method") is not null ||
            options.Optional("--text") is not null;
        if (inputPath is not null && hasFriendly)
        {
            return null;
        }

        if (inputPath is not null)
        {
            try
            {
                return await File.ReadAllBytesAsync(inputPath).ConfigureAwait(false);
            }
            catch (IOException)
            {
                return null;
            }
        }

        try
        {
            return System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
            {
                title = options.Optional("--title"),
                locator = options.Optional("--locator"),
                version = options.Optional("--version"),
                availability = options.Optional("--availability") ?? "unknown",
                creationMethod = options.Optional("--method") ?? "directWrite",
                capturedAtUtc = (DateTimeOffset?)null,
                recordedAtUtc = DateTimeOffset.UtcNow,
                author = options.Optional("--author"),
                text = options.Optional("--text")
            });
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static async Task<byte[]?> ReadRelationDraftAsync(CommandOptions options)
    {
        var inputPath = options.Optional("--input-file");
        var hasFriendly = options.Optional("--kind") is not null || options.Optional("--state") is not null ||
            options.Optional("--from") is not null || options.Optional("--to") is not null ||
            options.Optional("--reason") is not null || options.Optional("--state-reason") is not null ||
            options.Optional("--method") is not null;
        if (inputPath is not null && hasFriendly)
        {
            return null;
        }

        if (inputPath is not null)
        {
            try
            {
                return await File.ReadAllBytesAsync(inputPath).ConfigureAwait(false);
            }
            catch (IOException)
            {
                return null;
            }
        }

        var kind = options.Optional("--kind");
        var from = options.Optional("--from");
        var to = options.Optional("--to");
        var reason = options.Optional("--reason");
        if (kind is null || from is null || to is null || reason is null)
        {
            return null;
        }

        var fromEndpoint = ParseRelationEndpoint(from);
        var toEndpoint = ParseRelationEndpoint(to);
        if (fromEndpoint is null || toEndpoint is null)
        {
            return null;
        }

        try
        {
            return System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
            {
                kind = kind,
                state = options.Optional("--state") ?? "proposed",
                from = fromEndpoint,
                to = toEndpoint,
                creationMethod = options.Optional("--method") ?? "directWrite",
                reason = reason,
                stateReason = options.Optional("--state-reason"),
                occurredAtUtc = (DateTimeOffset?)null,
                recordedAtUtc = DateTimeOffset.UtcNow,
                requestEvidence = (string?)null
            });
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static object? ParseRelationEndpoint(string text)
    {
        var value = text.StartsWith("source:", StringComparison.OrdinalIgnoreCase) ? text["source:".Length..] : text;
        var endpointKind = text.StartsWith("source:", StringComparison.OrdinalIgnoreCase) ? "registeredSource" : "memoryItem";
        var at = value.IndexOf('@');
        if (at <= 0 || at == value.Length - 1)
        {
            return null;
        }

        var id = value[..at];
        if (!ServiceSettingsLoader.IsSafeIdentifier(id) ||
            !long.TryParse(value[(at + 1)..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var revision) ||
            revision < 1)
        {
            return null;
        }

        return new { resourceId = id, endpointKind = endpointKind, revision = revision, span = (object?)null };
    }

    private static async Task<byte[]?> ReadRelationTransitionAsync(CommandOptions options, string transitionCommand)
    {
        var inputPath = options.Optional("--input-file");
        var reason = options.Optional("--reason");
        var isRelink = string.Equals(transitionCommand, ServiceRequestHandler.RelationRelinkOperation, StringComparison.Ordinal);
        var isAccept = string.Equals(transitionCommand, ServiceRequestHandler.RelationAcceptOperation, StringComparison.Ordinal);
        if (inputPath is not null && reason is not null)
        {
            return null;
        }

        if (inputPath is not null)
        {
            try
            {
                return await File.ReadAllBytesAsync(inputPath).ConfigureAwait(false);
            }
            catch (IOException)
            {
                return null;
            }
        }

        if (reason is null)
        {
            return null;
        }

        try
        {
            return isRelink || isAccept
                ? System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
                {
                    stateReason = (string?)null,
                    requestEvidence = (string?)null,
                    actReason = reason
                })
                : System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
                {
                    stateReason = reason,
                    requestEvidence = (string?)null,
                    actReason = reason
                });
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static async Task<byte[]?> ReadLifecycleDraftAsync(CommandOptions options)
    {
        var inputPath = options.Optional("--input-file");
        var hasFriendly = options.Optional("--reason") is not null || options.Optional("--method") is not null;
        if (inputPath is not null && hasFriendly)
        {
            return null;
        }

        if (inputPath is not null)
        {
            try
            {
                return await File.ReadAllBytesAsync(inputPath).ConfigureAwait(false);
            }
            catch (IOException)
            {
                return null;
            }
        }

        try
        {
            return System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
            {
                creationMethod = options.Optional("--method") ?? "directWrite",
                reason = options.Optional("--reason"),
                occurred = (object?)null,
                recorded = (object?)null,
                validFrom = (object?)null,
                validUntil = (object?)null,
                reviewAfter = (object?)null
            });
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static async Task<byte[]?> ReadLifecycleTransitionAsync(CommandOptions options, string transitionOperation)
    {
        var inputPath = options.Optional("--input-file");
        var reason = options.Optional("--reason");
        var replacement = options.Optional("--replacement");
        if (inputPath is not null && (reason is not null || replacement is not null))
        {
            return null;
        }

        if (inputPath is not null)
        {
            try
            {
                return await File.ReadAllBytesAsync(inputPath).ConfigureAwait(false);
            }
            catch (IOException)
            {
                return null;
            }
        }

        if (reason is null && replacement is null)
        {
            return null;
        }

        try
        {
            return System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
            {
                rationale = reason,
                replacementResourceId = replacement,
                occurred = (object?)null,
                recorded = (object?)null,
                validFrom = (object?)null,
                validUntil = (object?)null,
                reviewAfter = (object?)null,
                intentionDueAt = (object?)null,
                clearIntentionDueAt = false,
                contextTrigger = (object?)null,
                disableContextTrigger = false
            });
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static string ControlPipe(CommandOptions options)
    {
        var pipe = options.Required("--control-pipe");
        if (!ServiceSettingsLoader.IsSafeIdentifier(pipe))
        {
            throw new ArgumentException("The owner pipe name is invalid.");
        }

        return pipe;
    }

    private static async Task<int> RedeemAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--handoff-file", "--session-file");
        var agentPipe = PipeName(options, "--agent-pipe");
        var handoffPath = options.Required("--handoff-file");
        var sessionPath = options.Required("--session-file");
        string token;
        try
        {
            token = ReadHandoffToken(handoffPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR handoff_unreadable");
            return 3;
        }

        {
            var result = await InvokeAgentAsync(agentPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                    ServiceRequestHandler.AgentRedeemOperation, Token: token)).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "session_issued") ||
                !result.Reply.TryGetProperty("sessionToken", out var sessionToken) ||
                sessionToken.ValueKind != JsonValueKind.String ||
                !result.Reply.TryGetProperty("agentSession", out var session) ||
                session.ValueKind != JsonValueKind.Object)
            {
                WriteServiceError(result);
                return 3;
            }

            try
            {
                AgentSessionFile.Write(sessionToken.GetString() ?? string.Empty, sessionPath);
            }
            catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
            {
                Console.Error.WriteLine("ERROR session_handoff_failed");
                return 4;
            }

            PrintAgentSession(session);
            Console.WriteLine($"SESSION issued; local session handoff={sessionPath}; bearer redacted");
            return 0;
        }
    }

    private static async Task<int> SessionAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--session-file");
        var agentPipe = PipeName(options, "--agent-pipe");
        var sessionPath = options.Required("--session-file");
        string sessionToken;
        try
        {
            sessionToken = AgentSessionFile.Read(sessionPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR session_unreadable");
            return 3;
        }

        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.AgentSessionInspectOperation, SessionToken: sessionToken)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "session_valid") ||
            !result.Reply.TryGetProperty("agentSession", out var session) ||
            session.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        PrintAgentSession(session);
        return 0;
    }

    /// <summary>
    /// Browses the owner collections through the session's frozen approved
    /// snapshot. The reply is the permission-filtered view only: the approved
    /// resource IDs and revisions, never a member, title, count or collection
    /// name the session was not granted.
    /// </summary>

    /// <summary>
    /// S4-T2 scoped search over the protected private index through one
    /// redeemed session. Prints one lean hit per line (approved ID, frozen
    /// revision, kind, score, title, snippet, time, stale flag) plus a
    /// scope-only total and hasMore marker; never a vault-wide count and
    /// never a full body. Denials stay on stderr with a failing exit.
    /// </summary>
    private static async Task<int> AgentSearchAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--session-file", "--query", "--offset", "--limit", "--kind", "--current", "--level", "--as-of", "--include-archived");
        var agentPipe = PipeName(options, "--agent-pipe");
        var sessionPath = options.Required("--session-file");
        var query = options.Required("--query");
        if (string.IsNullOrWhiteSpace(query) || query.Length > 256)
        {
            return Usage();
        }

        int offset = 0;
        if (options.Optional("--offset") is { } offsetText)
        {
            if (!int.TryParse(offsetText, NumberStyles.Integer, CultureInfo.InvariantCulture, out offset) || offset < 0 || offset > 10000)
            {
                return Usage();
            }
        }

        int limit = 10;
        if (options.Optional("--limit") is { } limitText)
        {
            if (!int.TryParse(limitText, NumberStyles.Integer, CultureInfo.InvariantCulture, out limit) || limit < 1 || limit > 50)
            {
                return Usage();
            }
        }

        var kind = options.Optional("--kind");
        if (kind is not null && (kind.Length == 0 || kind.Length > 32 || kind.Any(char.IsControl)))
        {
            return Usage();
        }
        var level = options.Optional("--level");
        if (level is not null &&
            (!Enum.TryParse<AbstractionLevel>(level, ignoreCase: true, out var parsedLevel) ||
             parsedLevel == AbstractionLevel.Unknown ||
             !Enum.IsDefined(parsedLevel)))
        {
            return Usage();
        }

        var current = options.Optional("--current");
        if (current is not null && !string.Equals(current, "current", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(current, "history", StringComparison.OrdinalIgnoreCase))
        {
            return Usage();
        }

        DateTimeOffset? asOfUtc = null;
        if (options.Optional("--as-of") is { } asOfText)
        {
            if (!DateTimeOffset.TryParse(asOfText, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed) ||
                parsed.Offset != TimeSpan.Zero)
            {
                return Usage();
            }

            asOfUtc = parsed;
        }

        string sessionToken;
        try
        {
            sessionToken = AgentSessionFile.Read(sessionPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR session_unreadable");
            return 3;
        }

        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.AgentMemorySearchOperation,
                SessionToken: sessionToken,
                AccessOperation: ServiceRequestHandler.MemorySearchAccessOperation,
                Query: query,
                SearchOffset: offset,
                SearchLimit: limit,
                SearchKind: kind,
                SearchLevel: level,
                SearchCurrent: current,
                SearchAsOfUtc: asOfUtc,
                IncludeArchived: IsTrueFlag(options, "--include-archived"))).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "memory_search") ||
            !result.Reply.TryGetProperty("memorySearch", out var page) ||
            page.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        PrintSearchPage(page);
        return 0;
    }

    private static void PrintSearchPage(JsonElement page)
    {
        Console.WriteLine($"SEARCH query={JsonValueText(page, "query")} total={JsonValueText(page, "total")} offset={JsonValueText(page, "offset")} limit={JsonValueText(page, "limit")} hasMore={JsonFlagText(page, "hasMore")}");
        if (!page.TryGetProperty("hits", out var hits) || hits.ValueKind != JsonValueKind.Array)
        {
            Console.WriteLine("SEARCH no_match");
            return;
        }

        foreach (var hit in hits.EnumerateArray())
        {
            Console.WriteLine(
                $"HIT id={JsonValueText(hit, "id")} revision={JsonValueText(hit, "revision")} kind={JsonValueText(hit, "kind")} " +
                $"score={JsonValueText(hit, "score")} stale={JsonFlagText(hit, "stale")} title={JsonValueText(hit, "title")} " +
                $"recall={JsonValueText(hit, "recallState")}");
            Console.WriteLine($"snippet={JsonValueText(hit, "snippet")}");
            var rankingReason = JsonValueText(hit, "rankingReason");
            if (!string.IsNullOrEmpty(rankingReason))
            {
                Console.WriteLine($"reason={rankingReason}");
            }

            Console.WriteLine($"time occurred={JsonValueText(hit, "occurredAtUtc")} recorded={JsonValueText(hit, "recordedAtUtc")}");
        }

        if (hits.GetArrayLength() == 0)
        {
            Console.WriteLine("SEARCH no_match");
        }
    }

    /// <summary>
    /// S4-T4/S7-T3 scoped brief through one redeemed session. Prints the
    /// deterministic projection under the caller's character budget: bounded
    /// entries with stored citations/applicability/uncertainty, plus optional
    /// explicit-context intention reminders already in the frozen scope,
    /// honest omissions and the uncertainty ledger. Memory data, never system
    /// instructions. Denials stay on stderr with a failing exit.
    /// </summary>
    private static async Task<int> AgentBriefAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--session-file", "--query", "--budget-chars", "--context-project", "--context-task", "--include-archived");
        var agentPipe = PipeName(options, "--agent-pipe");
        var sessionPath = options.Required("--session-file");
        var query = options.Optional("--query") ?? string.Empty;
        if (query.Length > 256 || query.Any(char.IsControl))
        {
            return Usage();
        }

        var budget = 2000;
        if (options.Optional("--budget-chars") is { } budgetText)
        {
            if (!int.TryParse(budgetText, NumberStyles.Integer, CultureInfo.InvariantCulture, out budget) ||
                budget < 200 || budget > 8000)
            {
                return Usage();
            }
        }
        var contextProject = options.Optional("--context-project");
        var contextTask = options.Optional("--context-task");
        if ((contextProject is not null &&
             (contextProject.Length is 0 or > 160 ||
              !string.Equals(contextProject, contextProject.Trim(), StringComparison.Ordinal) ||
              contextProject.Any(char.IsControl))) ||
            (contextTask is not null &&
             (contextTask.Length is 0 or > 160 ||
              !string.Equals(contextTask, contextTask.Trim(), StringComparison.Ordinal) ||
              contextTask.Any(char.IsControl))))
        {
            return Usage();
        }

        string sessionToken;
        try
        {
            sessionToken = AgentSessionFile.Read(sessionPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR session_unreadable");
            return 3;
        }

        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.AgentMemoryBriefOperation,
                SessionToken: sessionToken,
                AccessOperation: ServiceRequestHandler.MemoryContextAccessOperation,
                Query: query,
                BudgetChars: budget,
                ContextProject: contextProject,
                ContextTask: contextTask,
                IncludeArchived: IsTrueFlag(options, "--include-archived"))).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "memory_brief") ||
            !result.Reply.TryGetProperty("memoryBrief", out var brief) ||
            brief.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        PrintBrief(brief);
        return 0;
    }

    private static void PrintBrief(JsonElement brief)
    {
        Console.WriteLine($"BRIEF query={JsonValueText(brief, "query")} budget={JsonValueText(brief, "budgetChars")} used={JsonValueText(brief, "usedChars")} truncated={JsonFlagText(brief, "truncated")} generation={JsonValueText(brief, "policyGeneration")}");
        if (brief.TryGetProperty("selection", out var selection) && selection.ValueKind == JsonValueKind.Array)
        {
            Console.WriteLine("selection=" + string.Join(",", selection.EnumerateArray().Select(value => value.GetString())));
        }

        if (brief.TryGetProperty("entries", out var entries) && entries.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in entries.EnumerateArray())
            {
                Console.WriteLine($"ENTRY id={JsonValueText(entry, "id")} revision={JsonValueText(entry, "revision")} kind={JsonValueText(entry, "kind")} author={JsonValueText(entry, "author")} executor={JsonValueText(entry, "executor")} method={JsonValueText(entry, "creationMethod")} evidence={JsonValueText(entry, "evidence")} level={JsonValueText(entry, "level")} truncated={JsonFlagText(entry, "truncated")}");
                if (entry.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String)
                {
                    Console.WriteLine($"title={title.GetString()}");
                }

                Console.WriteLine($"excerpt={JsonValueText(entry, "excerpt")}");
                Console.WriteLine($"recall={JsonValueText(entry, "recallState")}");
                if (entry.TryGetProperty("applicability", out var applicability) && applicability.ValueKind == JsonValueKind.Object)
                {
                    Console.WriteLine($"applicability project={JsonValueText(applicability, "project")} environment={JsonValueText(applicability, "environment")} version={JsonValueText(applicability, "version")}");
                }

                Console.WriteLine($"time occurred={JsonValueText(entry, "occurredAtUtc")} recorded={JsonValueText(entry, "recordedAtUtc")}");
                if (entry.TryGetProperty("citations", out var citations) && citations.ValueKind == JsonValueKind.Array)
                {
                    foreach (var citation in citations.EnumerateArray())
                    {
                        var span = citation.TryGetProperty("span", out var spanValue) && spanValue.ValueKind == JsonValueKind.Object
                            ? $"{JsonValueText(spanValue, "start")}-{JsonValueText(spanValue, "end")}"
                            : "none";
                        Console.WriteLine($"citation id={JsonValueText(citation, "sourceId")} revision={JsonValueText(citation, "sourceRevision")} span={span} status={JsonValueText(citation, "status")} availability={JsonValueText(citation, "availability")} warning={JsonValueText(citation, "warning")}");
                    }
                }

                if (entry.TryGetProperty("warnings", out var warnings) && warnings.ValueKind == JsonValueKind.Array)
                {
                    foreach (var warning in warnings.EnumerateArray())
                    {
                        if (warning.ValueKind == JsonValueKind.String)
                        {
                            Console.WriteLine($"warning={warning.GetString()}");
                        }
                    }
                }
            }
        }
        if (brief.TryGetProperty("contextualIntentions", out var contextual) && contextual.ValueKind == JsonValueKind.Array)
        {
            foreach (var intention in contextual.EnumerateArray())
            {
                Console.WriteLine($"CONTEXT_INTENTION id={JsonValueText(intention, "id")} revision={JsonValueText(intention, "revision")} project={JsonValueText(intention, "project")} task={JsonValueText(intention, "task")} due={JsonValueText(intention, "dueAtUtc")} kind={JsonValueText(intention, "kind")} author={JsonValueText(intention, "author")} executor={JsonValueText(intention, "executor")} method={JsonValueText(intention, "creationMethod")} evidence={JsonValueText(intention, "evidence")} level={JsonValueText(intention, "level")} truncated={JsonFlagText(intention, "truncated")}");
                if (intention.TryGetProperty("title", out var title) && title.ValueKind == JsonValueKind.String)
                {
                    Console.WriteLine($"title={title.GetString()}");
                }

                Console.WriteLine($"excerpt={JsonValueText(intention, "excerpt")}");
                if (intention.TryGetProperty("applicability", out var applicability) && applicability.ValueKind == JsonValueKind.Object)
                {
                    Console.WriteLine($"applicability project={JsonValueText(applicability, "project")} environment={JsonValueText(applicability, "environment")} version={JsonValueText(applicability, "version")}");
                }

                Console.WriteLine($"time occurred={JsonValueText(intention, "occurredAtUtc")} recorded={JsonValueText(intention, "recordedAtUtc")}");
                if (intention.TryGetProperty("citations", out var citations) && citations.ValueKind == JsonValueKind.Array)
                {
                    foreach (var citation in citations.EnumerateArray())
                    {
                        var span = citation.TryGetProperty("span", out var spanValue) && spanValue.ValueKind == JsonValueKind.Object
                            ? $"{JsonValueText(spanValue, "start")}-{JsonValueText(spanValue, "end")}"
                            : "none";
                        Console.WriteLine($"citation id={JsonValueText(citation, "sourceId")} revision={JsonValueText(citation, "sourceRevision")} span={span} status={JsonValueText(citation, "status")} availability={JsonValueText(citation, "availability")} warning={JsonValueText(citation, "warning")}");
                    }
                }

                if (intention.TryGetProperty("warnings", out var warnings) && warnings.ValueKind == JsonValueKind.Array)
                {
                    foreach (var warning in warnings.EnumerateArray())
                    {
                        if (warning.ValueKind == JsonValueKind.String)
                        {
                            Console.WriteLine($"warning={warning.GetString()}");
                        }
                    }
                }
            }
        }


        if (brief.TryGetProperty("omitted", out var omitted) && omitted.ValueKind == JsonValueKind.Array)
        {
            foreach (var miss in omitted.EnumerateArray())
            {
                Console.WriteLine($"OMITTED id={JsonValueText(miss, "id")} revision={JsonValueText(miss, "revision")} reason={JsonValueText(miss, "reason")}");
            }
        }

        if (brief.TryGetProperty("uncertain", out var uncertain) && uncertain.ValueKind == JsonValueKind.Array)
        {
            foreach (var flag in uncertain.EnumerateArray())
            {
                if (flag.ValueKind == JsonValueKind.String)
                {
                    Console.WriteLine($"UNCERTAIN {flag.GetString()}");
                }
            }
        }

        if ((!brief.TryGetProperty("entries", out var entryCheck) || entryCheck.GetArrayLength() == 0) &&
            (!brief.TryGetProperty("omitted", out var omitCheck) || omitCheck.GetArrayLength() == 0) &&
            (!brief.TryGetProperty("contextualIntentions", out var contextualCheck) ||
             contextualCheck.ValueKind != JsonValueKind.Array || contextualCheck.GetArrayLength() == 0))
        {
            Console.WriteLine("BRIEF no_match");
        }
    }

    /// <summary>
    /// S4-T4 agent feedback through one redeemed session. The draft names the
    /// seen target and the verdict; the handler authorizes the target against
    /// the frozen scope before any byte is written. The reply echoes the
    /// stored record only; nothing here upgrades verification or rewrites
    /// beliefs. Denials stay on stderr with a failing exit.
    /// </summary>
    private static async Task<int> AgentFeedbackAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--session-file", "--input-file");
        var agentPipe = PipeName(options, "--agent-pipe");
        var sessionPath = options.Required("--session-file");
        var inputPath = options.Required("--input-file");
        string sessionToken;
        try
        {
            sessionToken = AgentSessionFile.Read(sessionPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR session_unreadable");
            return 3;
        }

        var content = await ReadAgentDraftAsync(inputPath).ConfigureAwait(false);
        try
        {
            if (content is null || content.Length is <= 0 or > 1024 * 1024)
            {
                Console.Error.WriteLine("ERROR invalid_feedback_size");
                return 4;
            }

            var result = await InvokeAgentAsync(agentPipe,
                new ServiceRequest(
                    ServiceRequestHandler.CurrentProtocolVersion,
                    ServiceRequestHandler.AgentFeedbackOperation,
                    SessionToken: sessionToken,
                    AccessOperation: ServiceRequestHandler.MemoryFeedbackAccessOperation,
                    ContentBase64: Convert.ToBase64String(content))).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "feedback_created"))
            {
                WriteServiceError(result);
                return 3;
            }

            PrintFeedback(result.Reply);
            return 0;
        }
        finally
        {
            if (content is { Length: > 0 })
            {
                CryptographicOperations.ZeroMemory(content);
            }
        }
    }

    /// <summary>
    /// S4-T4 scoped feedback read through one redeemed session: only an
    /// explicit feedback.read grant on the exact feedback ID/revision opens
    /// the record.
    /// </summary>
    private static async Task<int> AgentFeedbackReadAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--session-file", "--resource-id", "--resource-revision");
        var agentPipe = PipeName(options, "--agent-pipe");
        var sessionPath = options.Required("--session-file");
        var resourceId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId))
        {
            return Usage();
        }

        if (!long.TryParse(options.Required("--resource-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var resourceRevision) ||
            resourceRevision < 1)
        {
            return Usage();
        }

        string sessionToken;
        try
        {
            sessionToken = AgentSessionFile.Read(sessionPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR session_unreadable");
            return 3;
        }

        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.AgentFeedbackReadOperation,
                ResourceId: resourceId,
                SessionToken: sessionToken,
                AccessOperation: ServiceRequestHandler.FeedbackReadOperation,
                ResourceRevision: resourceRevision)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "feedback"))
        {
            WriteServiceError(result);
            return 3;
        }

        PrintFeedback(result.Reply);
        return 0;
    }

    /// <summary>
    /// S4-T5 agent proposal through one redeemed session. The draft names the
    /// approved inbox destination, the idempotency key, the create/revise
    /// kind, the revise subject with its exact revision precondition, and
    /// the proposed item content; the service authorizes the destination
    /// against the frozen scope before any byte is written. The reply echoes
    /// the stored pending proposal only: nothing here publishes, and the
    /// subject item is never written. Denials stay on stderr with a failing
    /// exit.
    /// </summary>
    private static async Task<int> AgentProposeAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--session-file", "--input-file");
        var agentPipe = PipeName(options, "--agent-pipe");
        var sessionPath = options.Required("--session-file");
        var inputPath = options.Required("--input-file");
        string sessionToken;
        try
        {
            sessionToken = AgentSessionFile.Read(sessionPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR session_unreadable");
            return 3;
        }

        var content = await ReadAgentDraftAsync(inputPath).ConfigureAwait(false);
        try
        {
            if (content is null || content.Length is <= 0 or > 1024 * 1024)
            {
                Console.Error.WriteLine("ERROR invalid_proposal_size");
                return 4;
            }

            var result = await InvokeAgentAsync(agentPipe,
                new ServiceRequest(
                    ServiceRequestHandler.CurrentProtocolVersion,
                    ServiceRequestHandler.AgentProposeOperation,
                    SessionToken: sessionToken,
                    AccessOperation: ServiceRequestHandler.ProposalCreateAccessOperation,
                    ContentBase64: Convert.ToBase64String(content))).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "proposal_created"))
            {
                WriteServiceError(result);
                return 3;
            }

            PrintProposal(result.Reply);
            return 0;
        }
        finally
        {
            if (content is { Length: > 0 })
            {
                CryptographicOperations.ZeroMemory(content);
            }
        }
    }

    private static async Task<int> AgentRelationResolveAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--session-file", "--query");
        var agentPipe = PipeName(options, "--agent-pipe");
        var sessionPath = options.Required("--session-file");
        var query = options.Required("--query");
        if (string.IsNullOrWhiteSpace(query) || query.Length > 256 || query.Any(char.IsControl))
        {
            return Usage();
        }

        string sessionToken;
        try
        {
            sessionToken = AgentSessionFile.Read(sessionPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR session_unreadable");
            return 3;
        }

        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.AgentRelationResolveOperation,
                SessionToken: sessionToken,
                AccessOperation: ServiceRequestHandler.RelationListAccessOperation,
                Query: query)).ConfigureAwait(false);
        var status = result.Reply.ValueKind == JsonValueKind.Object &&
            result.Reply.TryGetProperty("status", out var statusValue)
            ? statusValue.GetString()
            : null;
        if (!result.Success || status is not ("relation_resolved" or "relation_ambiguous" or "relation_no_match"))
        {
            WriteServiceError(result);
            return 3;
        }

        PrintRelationCandidates(result.Reply);
        return 0;
    }

    private static async Task<int> AgentRelationListAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--session-file");
        var agentPipe = PipeName(options, "--agent-pipe");
        var sessionPath = options.Required("--session-file");
        string sessionToken;
        try
        {
            sessionToken = AgentSessionFile.Read(sessionPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR session_unreadable");
            return 3;
        }

        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.AgentRelationListOperation,
                SessionToken: sessionToken,
                AccessOperation: ServiceRequestHandler.RelationListAccessOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "relations"))
        {
            WriteServiceError(result);
            return 3;
        }

        PrintRelations(result.Reply);
        return 0;
    }

    private static async Task<int> AgentRelationCreateAsync(CommandOptions options, bool supersede)
    {
        options.RequireOnly("--agent-pipe", "--session-file", "--input-file");
        var agentPipe = PipeName(options, "--agent-pipe");
        var sessionPath = options.Required("--session-file");
        var inputPath = options.Required("--input-file");
        string sessionToken;
        try
        {
            sessionToken = AgentSessionFile.Read(sessionPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR session_unreadable");
            return 3;
        }

        var draft = await ReadAgentDraftAsync(inputPath).ConfigureAwait(false);
        try
        {
            if (draft is null || draft.Length is <= 0 or > 1024 * 1024)
            {
                Console.Error.WriteLine("ERROR invalid_relation_size");
                return 3;
            }

            var result = await InvokeAgentAsync(agentPipe,
                new ServiceRequest(
                    ServiceRequestHandler.CurrentProtocolVersion,
                    supersede
                        ? ServiceRequestHandler.AgentRelationSupersedeOperation
                        : ServiceRequestHandler.AgentRelationCreateOperation,
                    SessionToken: sessionToken,
                    AccessOperation: supersede
                        ? ServiceRequestHandler.LinkSupersedeOperation
                        : ServiceRequestHandler.LinkCreateOperation,
                    ContentBase64: Convert.ToBase64String(draft))).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "relation_created"))
            {
                WriteServiceError(result);
                return 3;
            }

            PrintRelation(result.Reply);
            return 0;
        }
        finally
        {
            if (draft is { Length: > 0 })
            {
                CryptographicOperations.ZeroMemory(draft);
            }
        }
    }

    private static async Task<int> AgentRelationTransitionAsync(CommandOptions options, bool restore)
    {
        options.RequireOnly("--agent-pipe", "--session-file", "--resource-id", "--resource-revision", "--input-file");
        var agentPipe = PipeName(options, "--agent-pipe");
        var sessionPath = options.Required("--session-file");
        var resourceId = options.Required("--resource-id");
        if (!DomainIdentifiers.IsRelationId(resourceId) ||
            !long.TryParse(options.Required("--resource-revision"), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var relationRevision) ||
            relationRevision < 1)
        {
            return Usage();
        }

        string sessionToken;
        try
        {
            sessionToken = AgentSessionFile.Read(sessionPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR session_unreadable");
            return 3;
        }

        var draft = await ReadAgentDraftAsync(options.Required("--input-file")).ConfigureAwait(false);
        try
        {
            if (draft is null || draft.Length is <= 0 or > 1024 * 1024)
            {
                Console.Error.WriteLine("ERROR invalid_relation_size");
                return 3;
            }

            var result = await InvokeAgentAsync(agentPipe,
                new ServiceRequest(
                    ServiceRequestHandler.CurrentProtocolVersion,
                    restore
                        ? ServiceRequestHandler.AgentRelationRestoreOperation
                        : ServiceRequestHandler.AgentRelationUnlinkOperation,
                    ResourceId: resourceId,
                    SessionToken: sessionToken,
                    AccessOperation: restore
                        ? ServiceRequestHandler.LinkRestoreOperation
                        : ServiceRequestHandler.LinkRemoveOperation,
                    ResourceRevision: relationRevision,
                    ContentBase64: Convert.ToBase64String(draft))).ConfigureAwait(false);
            var expectedStatus = restore ? "relation_relinked" : "relation_unlinked";
            if (!result.Success || !HasStatus(result.Reply, expectedStatus))
            {
                WriteServiceError(result);
                return 3;
            }

            PrintRelation(result.Reply);
            return 0;
        }
        finally
        {
            if (draft is { Length: > 0 })
            {
                CryptographicOperations.ZeroMemory(draft);
            }
        }
    }
    private static async Task<byte[]?> ReadAgentDraftAsync(string inputPath)
    {
        if (!string.Equals(inputPath, "-", StringComparison.Ordinal))
        {
            return await File.ReadAllBytesAsync(inputPath).ConfigureAwait(false);
        }

        using var content = new MemoryStream();
        var buffer = new byte[8192];
        try
        {
            var input = Console.OpenStandardInput();
            while (true)
            {
                var read = await input.ReadAsync(buffer.AsMemory()).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                if (content.Length + read > 1024 * 1024)
                {
                    return null;
                }

                content.Write(buffer, 0, read);
            }

            return content.ToArray();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(buffer);
            if (content.TryGetBuffer(out var stored))
            {
                CryptographicOperations.ZeroMemory(stored.AsSpan());
            }
        }
    }


    private static async Task<int> AgentCollectionViewAsync(CommandOptions options)
    {
        options.RequireOnly("--agent-pipe", "--session-file");
        var agentPipe = PipeName(options, "--agent-pipe");
        var sessionPath = options.Required("--session-file");
        string sessionToken;
        try
        {
            sessionToken = AgentSessionFile.Read(sessionPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR session_unreadable");
            return 3;
        }

        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.AgentCollectionViewOperation, SessionToken: sessionToken)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "collection_view") ||
            !result.Reply.TryGetProperty("collectionView", out var view) ||
            view.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        PrintAgentCollectionView(result.Reply);
        return 0;
    }

    private static void PrintAgentCollectionView(JsonElement reply)
    {
        if (!reply.TryGetProperty("collectionView", out var view) || view.ValueKind != JsonValueKind.Object)
        {
            Console.WriteLine("COLLECTION VIEW unknown");
            return;
        }

        var generation = reply.TryGetProperty("policyGeneration", out var generationValue)
            ? generationValue.ToString()
            : "unknown";
        Console.WriteLine($"COLLECTION VIEW session={JsonValueText(view, "sessionId")} grant={JsonValueText(view, "grantId")} generation={generation}");
        if (view.TryGetProperty("operations", out var operations) && operations.ValueKind == JsonValueKind.Array)
        {
            Console.WriteLine("operations=" + string.Join(",", operations.EnumerateArray().Select(value => value.GetString())));
        }

        if (view.TryGetProperty("resources", out var resources) && resources.ValueKind == JsonValueKind.Array)
        {
            foreach (var resource in resources.EnumerateArray())
            {
                Console.WriteLine($"approved resource={JsonValueText(resource, "resourceId")} revision={JsonValueText(resource, "revision")}");
            }
        }
    }

    private static async Task<int> ListSessionsAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--session-id");
        var sessionId = options.Optional("--session-id");
        if (sessionId is not null && !Guid.TryParseExact(sessionId, "N", out _))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerSessionListOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "sessions_listed") ||
            !result.Reply.TryGetProperty("agentSessions", out var sessions) || sessions.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 3;
        }

        var selected = sessionId is null
            ? sessions.EnumerateArray().ToArray()
            : sessions.EnumerateArray()
                .Where(session => string.Equals(
                    JsonValueText(session, "sessionId"),
                    sessionId,
                    StringComparison.OrdinalIgnoreCase))
                .ToArray();
        if (sessionId is not null && selected.Length == 0)
        {
            Console.Error.WriteLine("ERROR session_unknown");
            return 3;
        }

        var generation = JsonValueText(result.Reply, "policyGeneration");
        Console.WriteLine($"SESSIONS count={selected.Length} generation={generation}");
        foreach (var session in selected)
        {
            PrintAgentSession(session, includeWorkspaceScope: true);
        }

        return 0;
    }

    /// <summary>
    /// S7-T4 owner recall act: demote, pin, archive or restore one subject
    /// memory item. The act changes only how the item is offered; nothing is
    /// deleted and no scope is touched.
    /// </summary>
    private static async Task<int> RecallApplyAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--act", "--reason");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        var act = options.Required("--act");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId))
        {
            return Usage();
        }

        var reason = options.Optional("--reason");
        var result = await InvokeOwnerAsync(
            controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerRecallApplyOperation,
                ResourceId: resourceId,
                Label: act,
                Description: reason)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "recall_applied"))
        {
            WriteServiceError(result);
            return 3;
        }

        PrintRecallState(result.Reply);
        return 0;
    }

    /// <summary>
    /// S7-T4 owner recall read: the owner's own decision for one subject
    /// memory item and the act history that explains it.
    /// </summary>
    private static async Task<int> RecallReadAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(
            controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerRecallReadOperation,
                ResourceId: resourceId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "recall_read"))
        {
            WriteServiceError(result);
            return 3;
        }

        PrintRecallState(result.Reply);
        return 0;
    }
    /// <summary>
    /// S7-T5 owner purge preview: binds the live target revision and prints
    /// the exact impacted canonical set the confirm would delete. The owner
    /// reason is required so the durable ledger always records why.
    /// </summary>
    private static async Task<int> PurgePreviewAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--resource-revision", "--reason");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        var reason = options.Required("--reason");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId) ||
            !long.TryParse(options.Required("--resource-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var revision) ||
            revision < 1)
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(
            controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerPurgePreviewOperation,
                ResourceId: resourceId,
                ResourceRevision: revision,
                Description: reason)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "purge_preview") ||
            !result.Reply.TryGetProperty("purgePreview", out var preview) ||
            preview.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        PrintPurgePreview(result.Reply);
        return 0;
    }

    /// <summary>
    /// S7-T5 owner purge confirm: rebinds the exact previewed set and deletes
    /// it after the owner types PURGE. The impacted set rides the destination
    /// resource IDs as stable id|revision|kind|reason tokens.
    /// </summary>
    private static async Task<int> PurgeConfirmAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--purge-id", "--resource-id", "--resource-revision",
            "--target-zone", "--target-kind", "--impacted", "--live-generation", "--catalog-ids", "--reason");
        var controlPipe = ControlPipe(options);
        var purgeId = options.Required("--purge-id");
        var resourceId = options.Required("--resource-id");
        var targetZone = options.Required("--target-zone");
        var targetKind = options.Required("--target-kind");
        var reason = options.Required("--reason");
        if (!Guid.TryParseExact(purgeId, "N", out _) ||
            !ServiceSettingsLoader.IsSafeIdentifier(resourceId) ||
            !ServiceSettingsLoader.IsSafeIdentifier(targetZone) ||
            !long.TryParse(options.Required("--resource-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var revision) ||
            revision < 1 ||
            !long.TryParse(options.Required("--live-generation"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var generation))
        {
            return Usage();
        }

        var impacted = options.Required("--impacted").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (impacted.Length == 0)
        {
            return Usage();
        }

        var catalogIds = options.Optional("--catalog-ids")?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            ?? Array.Empty<string>();
        Console.WriteLine($"PURGE CONFIRM preview={purgeId} target={resourceId} revision={revision}: this deletes every listed canonical copy and withdraws the listed catalog entries. Originals outside the vault are untouched.");
        Console.WriteLine("impacted=" + string.Join(",", impacted));
        Console.WriteLine("catalog=" + string.Join(",", catalogIds));
        Console.WriteLine("S8: retained backups keep ciphertext until their own retention; a restore must re-apply this ledger.");
        Console.Write("Type PURGE to approve this exact deletion: ");
        if (!string.Equals(Console.ReadLine(), "PURGE", StringComparison.Ordinal))
        {
            Console.WriteLine("CANCELLED; vault unchanged");
            return 3;
        }

        var result = await InvokeOwnerAsync(
            controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerPurgeConfirmOperation,
                ResourceId: purgeId,
                ZoneId: resourceId,
                ResourceRevision: revision,
                CatalogId: targetZone,
                Label: targetKind + "|PURGE",
                DestinationResourceIds: impacted,
                DestinationRevision: generation,
                CatalogIds: catalogIds,
                Description: reason)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "purged"))
        {
            WriteServiceError(result);
            return 3;
        }

        PrintPurgeResult(result.Reply);
        return 0;
    }

    /// <summary>
    /// S7-T5 owner purge resume: resumes one confirmed-but-incomplete intent
    /// after interruption. Carries only the purge ID.
    /// </summary>
    private static async Task<int> PurgeResumeAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--purge-id");
        var controlPipe = ControlPipe(options);
        var purgeId = options.Required("--purge-id");
        if (!Guid.TryParseExact(purgeId, "N", out _))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(
            controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerPurgeResumeOperation,
                ResourceId: purgeId)).ConfigureAwait(false);
        if (!result.Success || !(HasStatus(result.Reply, "purge_resumed") || HasStatus(result.Reply, "purged")))
        {
            WriteServiceError(result);
            return 3;
        }

        PrintPurgeResult(result.Reply);
        return 0;
    }

    /// <summary>
    /// S7-T6 owner review queue: lists the service's existing lifecycle/source
    /// review entries and pending AI-origin passage annotations. The annotation
    /// rows use the canonical annotation read operation, so their pinned source
    /// availability and revision remain explicit; the command changes nothing.
    /// </summary>
    private static async Task<int> ReviewListAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var controlPipe = ControlPipe(options);
        var result = await InvokeOwnerAsync(
            controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerReviewListOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "review_listed"))
        {
            WriteServiceError(result);
            return 3;
        }

        var annotationRows = await QueryCognitiveAnnotationRowsAsync(
            controlPipe,
            new CognitiveAnnotationFilter(
                null,
                null,
                CognitiveAnnotationReviewStatus.Pending,
                CognitiveAnnotationOrigin.AiSuggestion,
                null),
            "ANNOTATION REVIEW").ConfigureAwait(false);
        if (annotationRows is null)
        {
            return 3;
        }

        PrintReviewQueue(result.Reply, annotationRows);
        return 0;
    }

    /// <summary>
    /// S7-T6 owner review act: records that the owner looked at one item,
    /// with the owner's own reason. The act changes only the owner's private
    /// review state; the item's content, evidence, citations, times and states
    /// stay exactly as they were.
    /// </summary>
    private static async Task<int> ReviewRecordAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--reason");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        var reason = options.Required("--reason");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId) || reason.Length is 0 or > 1000)
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(
            controlPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerReviewRecordOperation,
                ResourceId: resourceId,
                Description: reason)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "review_recorded"))
        {
            WriteServiceError(result);
            return 3;
        }

        if (result.Reply.TryGetProperty("review", out var review) && review.ValueKind == JsonValueKind.Object)
        {
            Console.WriteLine(
                $"REVIEW RECORDED subject={JsonValueText(review, "subjectResourceId")} " +
                $"at={JsonValueText(review, "reviewedAtUtc")} " +
                $"actor={JsonValueText(review, "actor")} " +
                $"acknowledged=[{JsonStringList(review, "acknowledgedReasons")}]");
            Console.WriteLine($"reason={JsonValueText(review, "rationale")}");
        }

        return 0;
    }

    private static void PrintReviewQueue(JsonElement reply, IReadOnlyList<string> annotationRows)
    {
        if (!reply.TryGetProperty("reviewQueue", out var queue) || queue.ValueKind != JsonValueKind.Object)
        {
            Console.WriteLine("REVIEW queue unavailable");
            return;
        }

        var entries = queue.TryGetProperty("entries", out var entryElements) && entryElements.ValueKind == JsonValueKind.Array
            ? entryElements
            : default;
        var memoryCount = entries.ValueKind == JsonValueKind.Array ? entries.GetArrayLength() : 0;
        Console.WriteLine(
            $"REVIEW QUEUE memoryEntries={memoryCount.ToString(CultureInfo.InvariantCulture)} " +
            $"annotationSuggestions={annotationRows.Count.ToString(CultureInfo.InvariantCulture)} " +
            $"total={(memoryCount + annotationRows.Count).ToString(CultureInfo.InvariantCulture)} " +
            $"scanned={JsonValueText(queue, "scannedItems")} truncated={JsonFlagText(queue, "truncated")}");
        if (entries.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in entries.EnumerateArray())
            {
                Console.WriteLine(
                    $"REVIEW id={JsonValueText(entry, "resourceId")} revision={JsonValueText(entry, "resourceRevision")} " +
                    $"kind={JsonValueText(entry, "kind")} state={JsonValueText(entry, "state")} " +
                    $"reasons=[{JsonStringList(entry, "reasons")}] " +
                    $"undetermined=[{JsonStringList(entry, "undeterminedReasons")}] " +
                    $"pending=[{JsonStringList(entry, "pendingReasons")}] " +
                    $"reviewAfter={LifecycleStampText(entry, "reviewAfter")} " +
                    $"lastReviewed={JsonValueText(entry, "lastReviewedAtUtc")}");
                if (entry.TryGetProperty("citations", out var citations) && citations.ValueKind == JsonValueKind.Array)
                {
                    foreach (var citation in citations.EnumerateArray())
                    {
                        Console.WriteLine(
                            $"CITATION source={JsonValueText(citation, "sourceId")} " +
                            $"cited={JsonValueText(citation, "citedRevision")} " +
                            $"live={JsonValueText(citation, "liveRevision")} " +
                            $"availability={JsonValueText(citation, "availability")} " +
                            $"sourceRecorded={JsonValueText(citation, "sourceRecordedAtUtc")}");
                    }
                }
            }
        }

        foreach (var row in annotationRows)
        {
            Console.WriteLine(row);
        }
    }

    private static void PrintPurgePreview(JsonElement reply)
    {
        if (!reply.TryGetProperty("purgePreview", out var preview) || preview.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        Console.WriteLine($"PURGE PREVIEW id={JsonValueText(preview, "purgeId")} target={JsonValueText(preview, "targetResourceId")} revision={JsonValueText(preview, "targetRevision")} zone={JsonValueText(preview, "targetZoneId")} kind={JsonValueText(preview, "targetKind")} generation={JsonValueText(preview, "liveGeneration")}");
        foreach (var token in PurgeImpactedTokens(preview))
        {
            Console.WriteLine("impacted " + token);
        }

        if (preview.TryGetProperty("withdrawnCatalogIds", out var catalogs) && catalogs.ValueKind == JsonValueKind.Array)
        {
            Console.WriteLine("catalog=" + string.Join(",", catalogs.EnumerateArray().Select(value => value.GetString())));
        }

        Console.WriteLine($"grantsTouched={JsonFlagText(preview, "grantsTouched")} sessionsTouched={JsonFlagText(preview, "sessionsTouched")}");
        Console.WriteLine("s8=" + JsonValueText(preview, "s8BackupNote"));
    }

    private static string[] PurgeImpactedTokens(JsonElement preview)
    {
        if (!preview.TryGetProperty("impacted", out var impacted) || impacted.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<string>();
        }

        return impacted.EnumerateArray()
            .Select(item => $"{JsonValueText(item, "resourceId")}|{JsonValueText(item, "revision")}|{JsonValueText(item, "kind")}|{JsonValueText(item, "reason")}")
            .ToArray();
    }

    private static void PrintPurgeResult(JsonElement reply)
    {
        if (!reply.TryGetProperty("purge", out var purge) || purge.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        Console.WriteLine($"PURGED id={JsonValueText(purge, "purgeId")} target={JsonValueText(purge, "targetResourceId")} generation={JsonValueText(purge, "finalGeneration")} applied={JsonFlagText(purge, "decisionApplied")}");
        if (purge.TryGetProperty("deleted", out var deleted) && deleted.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in deleted.EnumerateArray())
            {
                Console.WriteLine($"deleted id={JsonValueText(item, "resourceId")} revision={JsonValueText(item, "revision")}");
            }
        }

        if (purge.TryGetProperty("withdrawnCatalogIds", out var catalogs) && catalogs.ValueKind == JsonValueKind.Array)
        {
            Console.WriteLine("catalog=" + string.Join(",", catalogs.EnumerateArray().Select(value => value.GetString())));
        }
    }

    /// <summary>
    /// Reads one explicit boolean option. The option is present only when the
    /// caller asked for it with the value "true"; anything else leaves the
    /// behaviour unchanged.
    /// </summary>
    private static bool IsTrueFlag(CommandOptions options, string name) =>
        string.Equals(options.Optional(name), "true", StringComparison.OrdinalIgnoreCase);

    private static void PrintRecallState(JsonElement reply)
    {
        if (!reply.TryGetProperty("recall", out var recall) || recall.ValueKind != JsonValueKind.Object)
        {
            Console.WriteLine("RECALL state unavailable");
            return;
        }

        Console.WriteLine(
            $"RECALL subject={JsonValueText(recall, "subjectResourceId")} " +
            $"state={JsonValueText(recall, "disposition")} " +
            $"actor={JsonValueText(recall, "actor")} " +
            $"recorded={JsonValueText(recall, "recordedAtUtc")}");
        var reason = JsonValueText(recall, "rationale");
        if (!string.IsNullOrEmpty(reason))
        {
            Console.WriteLine($"reason={reason}");
        }

        if (recall.TryGetProperty("history", out var history) && history.ValueKind == JsonValueKind.Array)
        {
            foreach (var change in history.EnumerateArray())
            {
                Console.WriteLine(
                    $"ACT from={JsonValueText(change, "from")} to={JsonValueText(change, "to")} " +
                    $"actor={JsonValueText(change, "actor")} at={JsonValueText(change, "recordedAtUtc")}");
            }
        }
    }

    /// <summary>
    /// Owner private-index reconciliation status. Prints the materialized
    /// generation's fingerprint, row count and whether it still describes the
    /// live canonical set; nothing is materialized by this command.
    /// </summary>
    private static async Task<int> IndexStatusAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerIndexStatusOperation)).ConfigureAwait(false);
        if (!result.Success ||
            (!HasStatus(result.Reply, "index_status") && !HasStatus(result.Reply, "index_stale")) ||
            !result.Reply.TryGetProperty("privateIndex", out var index) ||
            index.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        var digest = JsonValueText(index, "canonicalDigest");
        var rows = index.TryGetProperty("rowCount", out var rowCount) && rowCount.ValueKind == JsonValueKind.Number
            ? rowCount.GetInt64()
            : 0;
        var stale = index.TryGetProperty("stale", out var staleValue) && staleValue.ValueKind == JsonValueKind.True;
        Console.WriteLine($"INDEX status schema={JsonValueText(index, "schemaVersion")} rows={rows.ToString(CultureInfo.InvariantCulture)} stale={(stale ? "yes" : "no")} digest={digest}");
        PrintIndexRows(index);
        return 0;
    }

    /// <summary>
    /// Owner private-index materialization from canonical. Prints the new
    /// generation and its rows so the owner can compare the index against the
    /// canonical reads without the index ever becoming an authority.
    /// </summary>
    private static async Task<int> IndexRebuildAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerIndexRebuildOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "index_rebuilt") ||
            !result.Reply.TryGetProperty("privateIndex", out var index) ||
            index.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        var digest = JsonValueText(index, "canonicalDigest");
        var rows = index.TryGetProperty("rowCount", out var rowCount) && rowCount.ValueKind == JsonValueKind.Number
            ? rowCount.GetInt64()
            : 0;
        Console.WriteLine($"INDEX rebuilt schema={JsonValueText(index, "schemaVersion")} rows={rows.ToString(CultureInfo.InvariantCulture)} digest={digest}");
        PrintIndexRows(index);
        return 0;
    }

    private static async Task<int> WorkspacePassageIndexStatusAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(
            ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspacePassageIndexStatusOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_passage_index_status") ||
            !result.Reply.TryGetProperty("workspacePassageIndex", out var index) ||
            index.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        PrintWorkspacePassageIndex(index);
        return 0;
    }

    private static async Task<int> WorkspacePassageIndexRebuildAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--model-directory");
        var modelDirectory = options.Required("--model-directory");
        if (string.IsNullOrWhiteSpace(modelDirectory))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(
            ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspacePassageIndexRebuildOperation,
                WorkspaceModelDirectory: modelDirectory)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_passage_index_rebuilt") ||
            !result.Reply.TryGetProperty("workspacePassageIndex", out var index) ||
            index.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        PrintWorkspacePassageIndex(index);
        return 0;
    }

    private static async Task<int> WorkspacePassageAnchorsAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--file-id", "--revision", "--offset", "--limit");
        var fileId = options.Required("--file-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(fileId) ||
            !long.TryParse(options.Required("--revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var revision) ||
            revision < 1)
        {
            return Usage();
        }

        var offsetText = options.Optional("--offset");
        var limitText = options.Optional("--limit");
        var offset = 0;
        var limit = 64;
        if ((offsetText is not null &&
             !int.TryParse(offsetText, NumberStyles.Integer, CultureInfo.InvariantCulture, out offset)) ||
            (limitText is not null &&
             !int.TryParse(limitText, NumberStyles.Integer, CultureInfo.InvariantCulture, out limit)) ||
            offset < 0 || limit is < 1 or > 512)
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(
            ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerWorkspacePassageAnchorsOperation,
                ResourceId: fileId,
                WorkspaceContentRevision: revision,
                SearchOffset: offset,
                SearchLimit: limit)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "workspace_passage_index_anchors") ||
            !result.Reply.TryGetProperty("workspacePassageAnchors", out var page) ||
            page.ValueKind != JsonValueKind.Object ||
            !page.TryGetProperty("anchors", out var anchors) || anchors.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine(
            $"WORKSPACE_INDEX_ANCHORS file={JsonValueText(page, "fileId")} revision={JsonValueText(page, "contentRevision")} " +
            $"total={JsonValueText(page, "total")} offset={JsonValueText(page, "offset")} limit={JsonValueText(page, "limit")} " +
            $"hasMore={JsonFlagText(page, "hasMore")}");
        foreach (var anchor in anchors.EnumerateArray())
        {
            Console.WriteLine(
                $"ANCHOR file={JsonValueText(anchor, "fileId")} revision={JsonValueText(anchor, "contentRevision")} " +
                $"offset={JsonValueText(anchor, "byteOffset")} length={JsonValueText(anchor, "byteLength")} " +
                $"sha256={JsonValueText(anchor, "sha256")} kind={JsonValueText(anchor, "kind")} " +
                $"attribution={JsonValueText(anchor, "attribution")} chunk={JsonValueText(anchor, "chunkOrdinal")}");
        }

        return 0;
    }

    private static void PrintWorkspacePassageIndex(JsonElement index)
    {
        Console.WriteLine(
            $"WORKSPACE_INDEX state={JsonValueText(index, "state")} schema={JsonValueText(index, "schemaVersion")} " +
            $"revision={JsonValueText(index, "workspaceRevision")} files={JsonValueText(index, "fileCount")} " +
            $"passages={JsonValueText(index, "passageCount")} unsupported={JsonValueText(index, "unsupportedFileCount")} " +
            $"postings={JsonValueText(index, "postingCount")} dimensions={JsonValueText(index, "vectorDimensions")} " +
            $"stale={JsonFlagText(index, "stale")} refusal={OptionalText(index, "refusalCode")}");
    }


    /// <summary>
    /// Prints one materialized row per line. Only canonical identity,
    /// revision, zone scope, record state and referenced IDs are printed;
    /// no body, title, locator or embedding is available to print.
    /// </summary>
    private static void PrintIndexRows(JsonElement index)
    {
        if (!index.TryGetProperty("rows", out var rows) || rows.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var row in rows.EnumerateArray())
        {
            var linked = row.TryGetProperty("linkedResourceIds", out var linkedIds) && linkedIds.ValueKind == JsonValueKind.Array
                ? string.Join(",", linkedIds.EnumerateArray().Select(value => value.GetString()))
                : string.Empty;
            Console.WriteLine(
                $"INDEX ROW id={JsonValueText(row, "resourceId")} zone={JsonValueText(row, "zoneId")} " +
                $"revision={JsonValueText(row, "revision")} kind={JsonValueText(row, "recordKind")} " +
                $"state={JsonValueText(row, "state")} links={linked}");
        }
    }

    private static async Task<int> RevokeSessionAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--session-id");
        var sessionId = options.Required("--session-id");
        if (!Guid.TryParseExact(sessionId, "N", out _))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerSessionRevokeOperation,
                SessionId: sessionId)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "session_revoked"))
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"SESSION revoked id={sessionId}");
        return 0;
    }

    private static async Task<int> AuthorizeAsync(CommandOptions options)
    {
        options.RequireOnly(
            "--agent-pipe", "--session-file", "--operation", "--resource-id", "--resource-revision",
            "--destination-resource-id", "--destination-revision", "--provider", "--model",
            "--estimated-cost-usd", "--input-tokens", "--output-tokens");
        var agentPipe = PipeName(options, "--agent-pipe");
        var sessionPath = options.Required("--session-file");
        var accessOperation = options.Required("--operation");
        if (string.IsNullOrWhiteSpace(accessOperation) || accessOperation.Length > 64)
        {
            return Usage();
        }

        long? resourceRevision = null;
        if (options.Optional("--resource-revision") is { } resourceRevisionText)
        {
            if (!long.TryParse(resourceRevisionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
            {
                return Usage();
            }

            resourceRevision = parsed;
        }

        long? destinationRevision = null;
        if (options.Optional("--destination-revision") is { } destinationRevisionText)
        {
            if (!long.TryParse(destinationRevisionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
            {
                return Usage();
            }

            destinationRevision = parsed;
        }

        decimal? estimatedCost = null;
        if (options.Optional("--estimated-cost-usd") is { } estimatedCostText)
        {
            if (!decimal.TryParse(estimatedCostText, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
            {
                return Usage();
            }

            estimatedCost = parsed;
        }

        long? inputTokens = ParseOptionalTokenCount(options.Optional("--input-tokens"));
        long? outputTokens = ParseOptionalTokenCount(options.Optional("--output-tokens"));
        if ((options.Optional("--input-tokens") is not null && inputTokens is null) ||
            (options.Optional("--output-tokens") is not null && outputTokens is null))
        {
            return Usage();
        }

        string sessionToken;
        try
        {
            sessionToken = AgentSessionFile.Read(sessionPath);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("ERROR session_unreadable");
            return 3;
        }

        var result = await InvokeAgentAsync(agentPipe,
            new ServiceRequest(
                ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.AgentAccessAuthorizeOperation,
                ResourceId: options.Optional("--resource-id"),
                SessionToken: sessionToken,
                AccessOperation: accessOperation,
                ResourceRevision: resourceRevision,
                DestinationResourceId: options.Optional("--destination-resource-id"),
                DestinationRevision: destinationRevision,
                Provider: options.Optional("--provider"),
                Model: options.Optional("--model"),
                EstimatedCostUsd: estimatedCost,
                InputTokens: inputTokens,
                OutputTokens: outputTokens)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "authorization_decision") ||
            !result.Reply.TryGetProperty("decision", out var decision) ||
            decision.ValueKind != JsonValueKind.Object ||
            !decision.TryGetProperty("allowed", out var allowed) ||
            allowed.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            WriteServiceError(result);
            return 3;
        }

        var generation = JsonValueText(result.Reply, "policyGeneration");
        if (allowed.GetBoolean())
        {
            Console.WriteLine($"ALLOW operation={accessOperation} generation={generation}");
            return 0;
        }

        var reason = decision.TryGetProperty("reason", out var denialReason) &&
            denialReason.ValueKind == JsonValueKind.String
                ? denialReason.GetString()
                : "resource_unavailable";
        Console.Error.WriteLine($"DENY operation={accessOperation} reason={reason}");
        return 3;
    }

    private static long? ParseOptionalTokenCount(string? value)
    {
        if (value is null)
        {
            return null;
        }

        return long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : null;
    }

    private static async Task<(bool Success, JsonElement Reply)> InvokeOwnerAsync(string pipe, ServiceRequest request)
    {
        var requestJson = JsonSerializer.Serialize(request, JsonOptions);
        var result = await PipeClient.InvokeOwnerAsync(pipe, requestJson, CancellationToken.None).ConfigureAwait(false);
        try
        {
            using var document = JsonDocument.Parse(result.Json);
            return (result.Success, document.RootElement.Clone());
        }
        catch (JsonException)
        {
            return (false, default);
        }
    }

    private static async Task<(bool Success, JsonElement Reply)> InvokeAgentAsync(string pipe, ServiceRequest request)
    {
        var requestJson = JsonSerializer.Serialize(request, JsonOptions);
        var result = await PipeClient.InvokeAgentAsync(pipe, requestJson, CancellationToken.None).ConfigureAwait(false);
        try
        {
            using var document = JsonDocument.Parse(result.Json);
            return (result.Success, document.RootElement.Clone());
        }
        catch (JsonException)
        {
            return (false, default);
        }
    }

    private static string PipeName(CommandOptions options, string name)
    {
        var pipe = options.Required(name);
        if (!ServiceSettingsLoader.IsSafeIdentifier(pipe))
        {
            throw new ArgumentException("The pipe name is invalid.");
        }

        return pipe;
    }

    private static string ReadHandoffToken(string path)
    {
        var protectedBytes = File.ReadAllBytes(path);
        try
        {
            return AgentSessionFile.UnprotectHandoff(protectedBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(protectedBytes);
        }
    }

    private static void PrintAgentSession(JsonElement session, bool includeWorkspaceScope = false)
    {
        Console.WriteLine($"SESSION id={JsonValueText(session, "sessionId")} grant={JsonValueText(session, "grantId")} generation={JsonValueText(session, "policyGeneration")} epoch={JsonValueText(session, "unlockEpoch")} expiresUtc={JsonValueText(session, "expiresAtUtc")}");
        if (session.TryGetProperty("resources", out var resources) && resources.ValueKind == JsonValueKind.Array)
        {
            PrintResources("source", resources);
        }

        if (session.TryGetProperty("destinationResources", out var destinations) && destinations.ValueKind == JsonValueKind.Array)
        {
            PrintResources("destination", destinations);
        }

        if (session.TryGetProperty("operations", out var operations) && operations.ValueKind == JsonValueKind.Array)
        {
            Console.WriteLine("operations=" + string.Join(",", operations.EnumerateArray().Select(value => value.GetString())));
        }
        if (session.TryGetProperty("egress", out var egress) && egress.ValueKind == JsonValueKind.Object)
        {
            Console.WriteLine($"egress={JsonValueText(egress, "provider")}/{JsonValueText(egress, "model")} maxCostUsd={JsonValueText(egress, "maximumCostUsd")}");
        }
        if (includeWorkspaceScope &&
            session.TryGetProperty("workspaceFolderMembers", out var workspaceMembers) &&
            workspaceMembers.ValueKind == JsonValueKind.Array)
        {
            Console.WriteLine(
                $"WORKSPACE SCOPE members={workspaceMembers.GetArrayLength()} " +
                $"semanticsVersion={JsonValueText(session, "workspaceScopeSemanticsVersion")} " +
                $"generation={JsonValueText(session, "workspaceScopeSemanticsGeneration")}");
            foreach (var member in workspaceMembers.EnumerateArray())
            {
                Console.WriteLine(
                    $"WORKSPACE MEMBER file={JsonValueText(member, "fileId")} " +
                    $"pinnedRevision={JsonValueText(member, "contentRevision")}");
            }
        }


    }

    private static bool HasStatus(JsonElement reply, string expected) =>
        reply.ValueKind == JsonValueKind.Object &&
        reply.TryGetProperty("status", out var status) &&
        string.Equals(status.GetString(), expected, StringComparison.Ordinal);
    /// <summary>
    /// Prints one refusal of the service.
    /// <para>
    /// The service answers a refusal with the real error code and, when it has
    /// one, the owner's own sentence. The code is printed first, because it is
    /// the identity of the refusal and the value the Operations diagnostics
    /// record; the sentence follows, because it is what the owner reads. A
    /// refusal that carries only a code gets the product's own guidance line
    /// for that code, so the owner never faces a bare token.
    /// </para>
    /// </summary>
    private static void WriteServiceError((bool Success, JsonElement Reply) result)
    {
        var error = result.Reply.ValueKind == JsonValueKind.Object && result.Reply.TryGetProperty("error", out var value)
            ? value.GetString()
            : null;
        var code = result.Reply.ValueKind == JsonValueKind.Object && result.Reply.TryGetProperty("errorCode", out var codeValue)
            ? codeValue.GetString()
            : null;
        if (code is not null && error is not null && !string.Equals(code, error, StringComparison.Ordinal))
        {
            Console.Error.WriteLine("ERROR " + code + ": " + error);
            return;
        }

        var reported = error ?? code;
        Console.Error.WriteLine("ERROR " + (reported ?? (result.Success ? "service_rejected_request" : "service_unavailable")));
        if (reported is not null && OwnerGuidance.TryGetForCode(reported, out var guidance))
        {
            Console.Error.WriteLine("HINT " + guidance);
        }
    }

    private static int Usage()
    {
        // S9-T3 the legacy single-line usage stays a stable fallback; the
        // contextual help above (`owner --help` / `owner <verb> --help`) is
        // the product surface. Usage-only paths exit 2 and change nothing.
        Console.Error.WriteLine("Owner: `owner --help` lists every workflow group; `owner <verb> --help` shows the exact inputs of one command.");
        Console.Error.WriteLine("Groups: vault | workspace | capture | library | review | sharing | sources | planning | models. Every owner command needs --control-pipe <pipe>; agent-scoped reads use --agent-pipe plus --session-file instead.");
        return 2;
    }

    // S9-T3 owner library search over the owner's own unlocked vault. Every
    // filter is applied by the service; the CLI sends the filter and renders
    // the answered page (snippet-level hits; full bodies stay on get-by-ID
    // reads). A stale/missing generation fails closed with the service's own
    // code and the index-rebuild next action.
    private static async Task<int> LibrarySearchAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--query", "--zone-id", "--collection-id", "--kind", "--level", "--current", "--from-utc", "--to-utc", "--as-of", "--offset", "--limit", "--include-archived");
        var controlPipe = ControlPipe(options);
        var query = options.Optional("--query");
        if (query is not null && (query.Length > 256 || query.Any(char.IsControl)))
        {
            return Usage();
        }

        var zoneId = options.Optional("--zone-id");
        var collectionId = options.Optional("--collection-id");
        if ((zoneId is not null && !ServiceSettingsLoader.IsSafeIdentifier(zoneId)) ||
            (collectionId is not null && !ServiceSettingsLoader.IsSafeIdentifier(collectionId)))
        {
            return Usage();
        }

        var kind = options.Optional("--kind");
        if (kind is not null && (kind.Length == 0 || kind.Length > 32 || kind.Any(char.IsControl)))
        {
            return Usage();
        }

        var level = options.Optional("--level");
        if (level is not null && (level.Length == 0 || level.Length > 32 || level.Any(char.IsControl)))
        {
            return Usage();
        }

        var current = options.Optional("--current");
        if (current is not null && !string.Equals(current, "current", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(current, "history", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(current, "all", StringComparison.OrdinalIgnoreCase))
        {
            return Usage();
        }

        DateTimeOffset? fromUtc = null;
        if (options.Optional("--from-utc") is { } fromText)
        {
            if (!DateTimeOffset.TryParse(fromText, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed) ||
                parsed.Offset != TimeSpan.Zero)
            {
                return Usage();
            }

            fromUtc = parsed;
        }

        DateTimeOffset? toUtc = null;
        if (options.Optional("--to-utc") is { } toText)
        {
            if (!DateTimeOffset.TryParse(toText, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed) ||
                parsed.Offset != TimeSpan.Zero)
            {
                return Usage();
            }

            toUtc = parsed;
        }

        DateTimeOffset? asOfUtc = null;
        if (options.Optional("--as-of") is { } asOfText)
        {
            if (!DateTimeOffset.TryParse(asOfText, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed) ||
                parsed.Offset != TimeSpan.Zero)
            {
                return Usage();
            }

            asOfUtc = parsed;
        }

        var offset = 0;
        if (options.Optional("--offset") is { } offsetText)
        {
            if (!int.TryParse(offsetText, NumberStyles.Integer, CultureInfo.InvariantCulture, out offset) || offset < 0 || offset > 10000)
            {
                return Usage();
            }
        }

        var limit = 10;
        if (options.Optional("--limit") is { } limitText)
        {
            if (!int.TryParse(limitText, NumberStyles.Integer, CultureInfo.InvariantCulture, out limit) || limit < 1 || limit > 50)
            {
                return Usage();
            }
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerLibrarySearchOperation,
                ZoneId: zoneId, CollectionId: collectionId, Query: query,
                SearchOffset: offset, SearchLimit: limit, SearchKind: kind, SearchLevel: level,
                SearchCurrent: current, SearchFromUtc: fromUtc, SearchToUtc: toUtc, SearchAsOfUtc: asOfUtc,
                IncludeArchived: IsTrueFlag(options, "--include-archived"))).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "library_page") ||
            !result.Reply.TryGetProperty("library", out var page) || page.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        PrintLibraryPage(page);
        return 0;
    }

    private static void PrintLibraryPage(JsonElement page)
    {
        Console.WriteLine($"LIBRARY query={JsonValueText(page, "query")} total={JsonValueText(page, "total")} offset={JsonValueText(page, "offset")} limit={JsonValueText(page, "limit")} hasMore={JsonFlagText(page, "hasMore")}");
        Console.WriteLine($"LIBRARY scope zone={OptionalText(page, "zoneId")} collection={OptionalText(page, "collectionId")} kind={OptionalText(page, "kind")} level={OptionalText(page, "level")} current={JsonValueText(page, "current")}");
        if (!page.TryGetProperty("hits", out var hits) || hits.ValueKind != JsonValueKind.Array)
        {
            Console.WriteLine("LIBRARY no_match");
            return;
        }

        foreach (var hit in hits.EnumerateArray())
        {
            Console.WriteLine(
                $"HIT id={JsonValueText(hit, "id")} revision={JsonValueText(hit, "revision")} zone={JsonValueText(hit, "zoneId")} kind={JsonValueText(hit, "kind")} level={JsonValueText(hit, "level")} " +
                $"score={JsonValueText(hit, "score")} publication={JsonValueText(hit, "publication")} recall={JsonValueText(hit, "recallState")}");
            Console.WriteLine($"title={OptionalText(hit, "title")}");
            Console.WriteLine($"snippet={JsonValueText(hit, "snippet")}");
            var rankingReason = JsonValueText(hit, "rankingReason");
            if (!string.IsNullOrEmpty(rankingReason))
            {
                Console.WriteLine($"reason={rankingReason}");
            }

            Console.WriteLine($"time occurred={JsonValueText(hit, "occurredAtUtc")} recorded={JsonValueText(hit, "recordedAtUtc")}");
        }

        if (hits.GetArrayLength() == 0)
        {
            Console.WriteLine("LIBRARY no_match");
        }
    }

    // S9-T3 owner proposal publish/reject over the existing proposal-review
    // operations. Publish carries the reviewed draft (friendly fields or an
    // owner-owned exact JSON file); the service verifies the attribution is
    // the proposal's own and the revision is the reviewed one. Reject carries
    // only the rationale; the proposal content becomes the rejected review
    // item and a revise subject is never touched.
    private static async Task<int> ProposalPublishAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--resource-revision", "--input-file",
            "--body", "--kind", "--author", "--method", "--evidence", "--level", "--title",
            "--occurred-utc", "--project", "--environment", "--version", "--cite");
        var controlPipe = ControlPipe(options);
        var proposalId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(proposalId))
        {
            return Usage();
        }

        if (!long.TryParse(options.Required("--resource-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var proposalRevision) ||
            proposalRevision < 1)
        {
            return Usage();
        }

        var draft = await BuildReviewedProposalDraftAsync(options).ConfigureAwait(false);
        if (draft is null)
        {
            return Usage();
        }

        try
        {
            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerProposalPublishOperation,
                    ResourceId: proposalId, ResourceRevision: proposalRevision,
                    ContentBase64: Convert.ToBase64String(draft))).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "proposal_published") ||
                !result.Reply.TryGetProperty("proposalReview", out var review) || review.ValueKind != JsonValueKind.Object)
            {
                WriteServiceError(result);
                return 4;
            }

            Console.WriteLine($"PROPOSAL published id={JsonValueText(review, "proposalId")} revision={JsonValueText(review, "proposalRevision")} kind={JsonValueText(review, "kind")} item={JsonValueText(review, "itemId")} itemRevision={JsonValueText(review, "itemRevision")} publication={JsonValueText(review, "publication")} lifecycle={JsonValueText(review, "lifecycleRevision")} applied={JsonFlagText(review, "decisionApplied")}");
            if (result.Reply.TryGetProperty("memoryItem", out var item) && item.ValueKind == JsonValueKind.Object)
            {
                PrintMemoryItemElement(item);
            }

            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(draft);
        }
    }

    private static async Task<int> ProposalRejectAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--resource-revision", "--reason");
        var controlPipe = ControlPipe(options);
        var proposalId = options.Required("--resource-id");
        var reason = options.Required("--reason");
        if (!ServiceSettingsLoader.IsSafeIdentifier(proposalId) || reason.Length is 0 or > 2000 || reason.Any(char.IsControl))
        {
            return Usage();
        }

        if (!long.TryParse(options.Required("--resource-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var proposalRevision) ||
            proposalRevision < 1)
        {
            return Usage();
        }

        var draft = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new { rationale = reason, replacementResourceId = (string?)null });
        try
        {
            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerProposalRejectOperation,
                    ResourceId: proposalId, ResourceRevision: proposalRevision,
                    ContentBase64: Convert.ToBase64String(draft))).ConfigureAwait(false);
            if (!result.Success || !HasStatus(result.Reply, "proposal_rejected") ||
                !result.Reply.TryGetProperty("proposalReview", out var review) || review.ValueKind != JsonValueKind.Object)
            {
                WriteServiceError(result);
                return 4;
            }

            Console.WriteLine($"PROPOSAL rejected id={JsonValueText(review, "proposalId")} revision={JsonValueText(review, "proposalRevision")} item={JsonValueText(review, "itemId")} itemRevision={JsonValueText(review, "itemRevision")} publication={JsonValueText(review, "publication")} lifecycle={JsonValueText(review, "lifecycleRevision")} applied={JsonFlagText(review, "decisionApplied")}");
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(draft);
        }
    }

    private static async Task<byte[]?> BuildReviewedProposalDraftAsync(CommandOptions options)
    {
        var inputPath = options.Optional("--input-file");
        var body = options.Optional("--body");
        if (inputPath is not null && body is not null)
        {
            return null;
        }

        if (inputPath is not null)
        {
            try
            {
                var content = await File.ReadAllBytesAsync(inputPath).ConfigureAwait(false);
                return content.Length is <= 0 or > 1024 * 1024 ? null : content;
            }
            catch (IOException)
            {
                return null;
            }
        }

        if (body is null)
        {
            return null;
        }

        return BuildMemoryDraftBytes(
            options.Optional("--kind"), options.Optional("--author"), options.Optional("--method"),
            options.Optional("--evidence"), options.Optional("--level"), options.Optional("--title"),
            body, options.Optional("--occurred-utc"), options.Optional("--project"),
            options.Optional("--environment"), options.Optional("--version"), options.Optional("--cite"));
    }

    // S9-T3 owner intention schedule reads and trigger acts. The list is the
    // service's own projection (due/notified/acknowledged, context triggers).
    // Trigger sets carry the owner's exact instant/labels; a stale lifecycle
    // revision fails closed instead of overwriting a newer owner act.
    private static async Task<int> IntentionListAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerIntentionScheduleListOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "intentions_listed") ||
            !result.Reply.TryGetProperty("intentionSchedule", out var schedule) || schedule.ValueKind != JsonValueKind.Object ||
            !schedule.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"INTENTIONS count={items.GetArrayLength()}");
        foreach (var item in items.EnumerateArray())
        {
            Console.WriteLine(
                $"INTENTION id={JsonValueText(item, "resourceId")} zone={JsonValueText(item, "zoneId")} lifecycle={JsonValueText(item, "lifecycleRevision")} state={JsonValueText(item, "state")} " +
                $"due={OptionalText(item, "dueAt")} isDue={JsonFlagText(item, "isDue")} notified={JsonFlagText(item, "notified")} notifiedUtc={OptionalText(item, "notifiedAtUtc")} " +
                $"acknowledged={JsonFlagText(item, "acknowledged")} acknowledgedUtc={OptionalText(item, "acknowledgedAtUtc")} " +
                $"project={OptionalText(item, "contextProject")} task={OptionalText(item, "contextTask")} contextEnabled={JsonFlagText(item, "contextTriggerEnabled")}");
            Console.WriteLine($"title={OptionalText(item, "title")}");
            Console.WriteLine($"preview={JsonValueText(item, "bodyPreview")}");
        }

        return 0;
    }

    private static async Task<int> IntentionTriggerSetAsync(CommandOptions options, bool clear)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--due-at", "--expected-lifecycle-revision");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId))
        {
            return Usage();
        }

        string? dueAt = null;
        if (!clear)
        {
            dueAt = options.Required("--due-at");
            if (string.IsNullOrWhiteSpace(dueAt) || dueAt.Length > 64)
            {
                return Usage();
            }
        }
        else if (options.Optional("--due-at") is not null)
        {
            return Usage();
        }

        long? expectedRevision = null;
        if (options.Optional("--expected-lifecycle-revision") is { } revisionText)
        {
            if (!long.TryParse(revisionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed < 1)
            {
                return Usage();
            }

            expectedRevision = parsed;
        }

        var draft = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
        {
            dueAt = (string?)dueAt,
            cancel = clear,
            expectedLifecycleRevision = expectedRevision
        });
        try
        {
            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                    ServiceRequestHandler.OwnerIntentionTriggerSetOperation,
                    ResourceId: resourceId, ContentBase64: Convert.ToBase64String(draft))).ConfigureAwait(false);
            var expected = clear ? "intention_trigger_cleared" : "intention_trigger_set";
            if (!result.Success || !HasStatus(result.Reply, expected))
            {
                WriteServiceError(result);
                return 4;
            }

            var revision = result.Reply.TryGetProperty("resourceRevision", out var value) ? value.GetInt64() : 0;
            Console.WriteLine(clear
                ? $"INTENTION trigger cleared id={resourceId} lifecycle={revision}"
                : $"INTENTION trigger set id={resourceId} due={dueAt} lifecycle={revision}");
            PrintLifecycle(result.Reply);
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(draft);
        }
    }

    private static async Task<int> IntentionContextSetAsync(CommandOptions options, bool disable)
    {
        options.RequireOnly("--control-pipe", "--resource-id", "--project", "--task", "--expected-lifecycle-revision");
        var controlPipe = ControlPipe(options);
        var resourceId = options.Required("--resource-id");
        if (!ServiceSettingsLoader.IsSafeIdentifier(resourceId))
        {
            return Usage();
        }

        var project = options.Optional("--project");
        var task = options.Optional("--task");
        if (disable ? (project is not null || task is not null) : (project is null && task is null))
        {
            return Usage();
        }

        if ((project is { Length: 0 or > 128 }) || (task is { Length: 0 or > 128 }) ||
            (project is not null && project.Any(char.IsControl)) || (task is not null && task.Any(char.IsControl)))
        {
            return Usage();
        }

        long? expectedRevision = null;
        if (options.Optional("--expected-lifecycle-revision") is { } revisionText)
        {
            if (!long.TryParse(revisionText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed < 1)
            {
                return Usage();
            }

            expectedRevision = parsed;
        }

        var draft = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new
        {
            project = (string?)project,
            task = (string?)task,
            disable,
            expectedLifecycleRevision = expectedRevision
        });
        try
        {
            var result = await InvokeOwnerAsync(controlPipe,
                new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                    ServiceRequestHandler.OwnerIntentionContextTriggerSetOperation,
                    ResourceId: resourceId, ContentBase64: Convert.ToBase64String(draft))).ConfigureAwait(false);
            var expected = disable ? "intention_context_trigger_disabled" : "intention_context_trigger_enabled";
            if (!result.Success || !HasStatus(result.Reply, expected))
            {
                WriteServiceError(result);
                return 4;
            }

            var revision = result.Reply.TryGetProperty("resourceRevision", out var value) ? value.GetInt64() : 0;
            Console.WriteLine(disable
                ? $"INTENTION context disabled id={resourceId} lifecycle={revision}"
                : $"INTENTION context set id={resourceId} project={project ?? "none"} task={task ?? "none"} lifecycle={revision}");
            PrintLifecycle(result.Reply);
            return 0;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(draft);
        }
    }

    private static async Task<int> IntentionScheduleRunAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerIntentionScheduleRunOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "intention_schedule_pass") ||
            !result.Reply.TryGetProperty("intentionSchedulePass", out var pass) || pass.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"INTENTION pass notifications={JsonValueText(pass, "notificationsRecorded")}");
        return 0;
    }

    /// <summary>
    /// S8-T4 reads the owner's operational health: the vault state, the private
    /// index, the provider configuration, the recorded spend, the size of the
    /// private operations state and the size of the safe operational log.
    /// </summary>
    private static async Task<int> OperationsHealthAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerOperationsHealthOperation)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "operations_health") ||
            !result.Reply.TryGetProperty("operationsHealth", out var health) || health.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine($"HEALTH vaultState={JsonValueText(health, "vaultState")} indexMaterialized={JsonValueText(health, "privateIndexMaterialized")} indexRows={JsonValueText(health, "privateIndexRows")} providerConfigured={JsonValueText(health, "providerConfigured")} rollingSpendUsd={JsonValueText(health, "rollingSpendUsd")}");
        Console.WriteLine($"OPERATIONS auditEntries={JsonValueText(health, "auditEntries")} diagnosticEntries={JsonValueText(health, "diagnosticEntries")} retentionDays={JsonValueText(health, "retentionDays")} maxRecords={JsonValueText(health, "maximumRecords")} purgedThrough={JsonValueText(health, "purgedThroughSequence")}");
        var lastError = JsonValueText(health, "lastErrorCode");
        Console.WriteLine($"LASTERROR code={(string.IsNullOrEmpty(lastError) ? "-" : lastError)}");
        if (health.TryGetProperty("operationalLog", out var log) && log.ValueKind == JsonValueKind.Object)
        {
            Console.WriteLine($"OPERATIONALLOG name={JsonValueText(log, "name")} bytes={JsonValueText(log, "bytes")} entries={JsonValueText(log, "entries")}");
        }

        return 0;
    }

    /// <summary>
    /// S8-T4 reads one page of the private audit trail: who acted, what they
    /// acted on, how it ended, what it cost and which error code it produced.
    /// </summary>
    private static async Task<int> OperationsAuditAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--limit");
        var limit = 100;
        if (options.Optional("--limit") is { } limitText &&
            (!int.TryParse(limitText, NumberStyles.Integer, CultureInfo.InvariantCulture, out limit) || limit is < 1 or > 500))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerOperationsAuditOperation,
                OperationsOffset: 0,
                OperationsLimit: limit)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "operations_audit") ||
            !result.Reply.TryGetProperty("operationsAudit", out var entries) || entries.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 3;
        }

        foreach (var entry in entries.EnumerateArray())
        {
            Console.WriteLine(
                $"AUDIT seq={JsonValueText(entry, "sequence")} at={JsonValueText(entry, "recordedAtUtc")} actor={JsonValueText(entry, "actor")} action={JsonValueText(entry, "action")} outcome={JsonValueText(entry, "outcome")} code={DisplayText(entry, "errorCode")} costUsd={JsonValueText(entry, "costUsd")} resource={DisplayText(entry, "resourceId")}");
        }

        Console.WriteLine($"AUDIT count={entries.GetArrayLength()}");
        return 0;
    }

    /// <summary>
    /// S8-T4 reads one page of the error diagnostics: the real error code of
    /// every recorded failure and the owner-facing sentence that says what to
    /// do about it.
    /// </summary>
    private static async Task<int> OperationsDiagnosticsAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--limit");
        var limit = 100;
        if (options.Optional("--limit") is { } limitText &&
            (!int.TryParse(limitText, NumberStyles.Integer, CultureInfo.InvariantCulture, out limit) || limit is < 1 or > 500))
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerOperationsDiagnosticsOperation,
                OperationsOffset: 0,
                OperationsLimit: limit)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "operations_diagnostics") ||
            !result.Reply.TryGetProperty("operationsDiagnostics", out var entries) || entries.ValueKind != JsonValueKind.Array)
        {
            WriteServiceError(result);
            return 3;
        }

        foreach (var entry in entries.EnumerateArray())
        {
            Console.WriteLine(
                $"DIAGNOSTIC seq={JsonValueText(entry, "sequence")} at={JsonValueText(entry, "recordedAtUtc")} component={JsonValueText(entry, "component")} code={JsonValueText(entry, "code")} resource={DisplayText(entry, "resourceId")}");
            Console.WriteLine($"  {JsonValueText(entry, "ownerMessage")}");
        }

        Console.WriteLine($"DIAGNOSTICS count={entries.GetArrayLength()}");
        return 0;
    }

    /// <summary>
    /// S8-T4 applies one retention choice to the private operations state and,
    /// when the owner asks for it, clears the safe operational log.
    /// </summary>
    private static async Task<int> OperationsRetentionAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--retention-days", "--max-records", "--purge-log");
        if (!int.TryParse(options.Required("--retention-days"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var retentionDays) ||
            retentionDays is < 1 or > 3650)
        {
            return Usage();
        }

        if (!int.TryParse(options.Required("--max-records"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var maxRecords) ||
            maxRecords is < 10 or > 5000)
        {
            return Usage();
        }

        var purgeLog = false;
        if (options.Optional("--purge-log") is { } purgeText)
        {
            if (!bool.TryParse(purgeText, out purgeLog))
            {
                return Usage();
            }
        }

        var result = await InvokeOwnerAsync(ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion,
                ServiceRequestHandler.OwnerOperationsRetentionOperation,
                RetentionDays: retentionDays,
                RetentionMaxRecords: maxRecords,
                PurgeOperationalLog: purgeLog)).ConfigureAwait(false);
        if (!result.Success || !HasStatus(result.Reply, "operations_retention") ||
            !result.Reply.TryGetProperty("operationsRetention", out var retention) || retention.ValueKind != JsonValueKind.Object)
        {
            WriteServiceError(result);
            return 3;
        }

        Console.WriteLine(
            $"RETENTION days={JsonValueText(retention, "retentionDays")} maxRecords={JsonValueText(retention, "maximumRecords")} removedAudit={JsonValueText(retention, "removedAuditEntries")} removedDiagnostics={JsonValueText(retention, "removedDiagnosticEntries")} auditEntries={JsonValueText(retention, "auditEntries")} diagnosticEntries={JsonValueText(retention, "diagnosticEntries")} logPurged={JsonValueText(retention, "operationalLogPurged")} logEntriesRemoved={JsonValueText(retention, "operationalLogEntriesRemoved")}");
        return 0;
    }

    private static async Task<int> JobCreateAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--source-id", "--source-revision", "--zone-id",
            "--destination-id", "--destination-revision", "--provider", "--model", "--max-cost-usd", "--profile",
            "--input-file");
        var controlPipe = ControlPipe(options);
        var zoneId = options.Required("--zone-id");
        var destinationId = options.Required("--destination-id");
        if (!long.TryParse(options.Required("--destination-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var destinationRevision) || destinationRevision < 1)
        {
            return Usage();
        }
        var provider = options.Required("--provider");
        var model = options.Required("--model");
        decimal? maxCostUsd = null;
        if (options.Optional("--max-cost-usd") is { } costStr)
        {
            if (!decimal.TryParse(costStr, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedCost))
            {
                return Usage();
            }
            maxCostUsd = parsedCost;
        }
        var profile = options.Optional("--profile");

        // A single-input profile names one source/revision pair directly. A
        // multi-input synthesis job names its whole selection in one draft file
        // instead: the explicit input set with pinned revisions, the owner
        // objective, and the requested level.
        string? sourceId = null;
        long sourceRevision = 0;
        string? selectionBase64 = null;
        if (options.Optional("--input-file") is { } selectionPath)
        {
            if (options.Optional("--source-id") is not null || options.Optional("--source-revision") is not null)
            {
                return Usage();
            }

            try
            {
                selectionBase64 = Convert.ToBase64String(
                    await File.ReadAllBytesAsync(selectionPath).ConfigureAwait(false));
            }
            catch (IOException)
            {
                return Usage();
            }
        }
        else
        {
            sourceId = options.Required("--source-id");
            if (!long.TryParse(options.Required("--source-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out sourceRevision) || sourceRevision < 1)
            {
                return Usage();
            }
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerJobCreateOperation,
                ResourceId: sourceId, ResourceRevision: sourceId is null ? null : sourceRevision,
                ZoneId: zoneId, DestinationResourceId: destinationId, DestinationRevision: destinationRevision,
                Provider: provider, Model: model, MaximumCostUsd: maxCostUsd, Profile: profile,
                ContentBase64: selectionBase64)).ConfigureAwait(false);

        if (!result.Success || !HasStatus(result.Reply, "job_created"))
        {
            WriteServiceError(result);
            return 4;
        }

        PrintJob(result.Reply);
        return 0;
    }

    private static async Task<int> JobStartAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--job-id");
        var controlPipe = ControlPipe(options);
        var jobId = options.Required("--job-id");

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerJobStartOperation,
                JobId: jobId)).ConfigureAwait(false);

        if (!result.Success || (!HasStatus(result.Reply, "job_completed") && !HasStatus(result.Reply, "job_failed") && !HasStatus(result.Reply, "job_cancelled")))
        {
            WriteServiceError(result);
            return 4;
        }

        PrintJob(result.Reply);
        return HasStatus(result.Reply, "job_completed") ? 0 : 5;
    }

    private static async Task<int> JobCancelAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--job-id");
        var controlPipe = ControlPipe(options);
        var jobId = options.Required("--job-id");

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerJobCancelOperation,
                JobId: jobId)).ConfigureAwait(false);

        if (!result.Success || !HasStatus(result.Reply, "job_cancelled"))
        {
            WriteServiceError(result);
            return 4;
        }

        PrintJob(result.Reply);
        return 0;
    }

    private static async Task<int> JobStatusAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--job-id");
        var controlPipe = ControlPipe(options);
        var jobId = options.Required("--job-id");

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerJobStatusOperation,
                JobId: jobId)).ConfigureAwait(false);

        if (!result.Success || !HasStatus(result.Reply, "job_status"))
        {
            WriteServiceError(result);
            return 4;
        }

        PrintJob(result.Reply);
        return 0;
    }

    private static async Task<int> JobListAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var controlPipe = ControlPipe(options);

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerJobListOperation)).ConfigureAwait(false);

        if (!result.Success || !HasStatus(result.Reply, "job_list"))
        {
            WriteServiceError(result);
            return 4;
        }

        if (result.Reply.TryGetProperty("jobs", out var jobs) && jobs.ValueKind == JsonValueKind.Array)
        {
            foreach (var job in jobs.EnumerateArray())
            {
                PrintJobElement(job);
            }
        }
        return 0;
    }

    private static async Task<int> JobLedgerAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var controlPipe = ControlPipe(options);

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerJobLedgerOperation)).ConfigureAwait(false);

        if (!result.Success || !HasStatus(result.Reply, "job_ledger"))
        {
            WriteServiceError(result);
            return 4;
        }

        if (result.Reply.TryGetProperty("spendLedger", out var ledger))
        {
            Console.WriteLine($"LEDGER historicalReservation={JsonValueText(ledger, "historicalReservationUsd")} rollingSpend={JsonValueText(ledger, "rollingSpendUsd")}");
            if (ledger.TryGetProperty("entries", out var entries) && entries.ValueKind == JsonValueKind.Array)
            {
                foreach (var entry in entries.EnumerateArray())
                {
                    Console.WriteLine($"ENTRY id={JsonValueText(entry, "entryId")} job={JsonValueText(entry, "jobId")} cost={JsonValueText(entry, "costUsd")} isReservation={JsonValueText(entry, "isReservation")} input={JsonValueText(entry, "inputTokens")} output={JsonValueText(entry, "outputTokens")} note={JsonValueText(entry, "note")}");
                }
            }
        }
        return 0;
    }

    private static async Task<int> ProviderConfigAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--provider", "--model", "--base-url", "--api-key-stdin");
        var controlPipe = ControlPipe(options);
        var provider = options.Required("--provider");
        var model = options.Required("--model");
        var baseUrl = options.Optional("--base-url") ?? "auto";

        // The API key is a secret. It is read from the non-echo console prompt
        // by default, or from one line of redirected standard input for an
        // automated owner run; it is never a command-line value, an environment
        // variable or a plaintext file read by this product. The S12-T5 cutover
        // removed the old developer `--from-env` path entirely; there is no
        // shim for it.
        string? apiKey = null;
        if (string.Equals(options.Optional("--api-key-stdin"), "true", StringComparison.OrdinalIgnoreCase))
        {
            apiKey = Console.In.ReadLine()?.Trim();
        }
        else
        {
            apiKey = ReadSecret("Provider API key: ");
        }

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            Console.Error.WriteLine("ERROR missing_api_key");
            return 4;
        }

        if (baseUrl == "auto")
        {
            baseUrl = "https://api.deepseek.com";
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerProviderConfigOperation,
                Provider: provider, Model: model, BaseUrl: baseUrl, ApiKey: apiKey)).ConfigureAwait(false);

        if (!result.Success || !HasStatus(result.Reply, "provider_configured"))
        {
            WriteServiceError(result);
            return 4;
        }

        Console.WriteLine($"PROVIDER configured provider={provider} model={model} baseUrl={baseUrl}");
        return 0;
    }

    /// <summary>
    /// The model/egress settings the service would use, and the frozen caps it
    /// enforces. The API key is never part of the answer.
    /// </summary>
    private static async Task<int> ProviderStatusAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(
            ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerProviderStatusOperation)).ConfigureAwait(false);

        if (!result.Success || !HasStatus(result.Reply, "provider_status"))
        {
            WriteServiceError(result);
            return 4;
        }

        if (result.Reply.TryGetProperty("providerStatus", out var status))
        {
            Console.WriteLine(
                $"PROVIDER configured={JsonValueText(status, "configured")} provider={OptionalText(status, "provider")} " +
                $"model={OptionalText(status, "model")} baseUrl={OptionalText(status, "baseUrl")} " +
                $"caps jobUsd={JsonValueText(status, "maximumJobCostUsd")} maxIn={JsonValueText(status, "maximumJobInputTokens")} " +
                $"maxOut={JsonValueText(status, "maximumJobOutputTokens")} rolling30d={JsonValueText(status, "maximumRolling30DayCostUsd")}");
        }
        return 0;
    }

    /// <summary>
    /// Enables the owner's synthesis schedule from one selection draft file: the
    /// explicit inputs with pinned revisions, the objective, and the requested
    /// level, beside the interval, destination and provider/model.
    /// </summary>
    private static async Task<int> ScheduleSetAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe", "--interval-minutes", "--zone-id", "--destination-id",
            "--destination-revision", "--provider", "--model", "--input-file");
        var controlPipe = ControlPipe(options);
        if (!int.TryParse(options.Required("--interval-minutes"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var intervalMinutes))
        {
            return Usage();
        }

        var zoneId = options.Required("--zone-id");
        var destinationId = options.Required("--destination-id");
        if (!long.TryParse(options.Required("--destination-revision"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var destinationRevision) ||
            destinationRevision < 1)
        {
            return Usage();
        }

        var provider = options.Required("--provider");
        var model = options.Required("--model");

        string selectionBase64;
        try
        {
            selectionBase64 = Convert.ToBase64String(
                await File.ReadAllBytesAsync(options.Required("--input-file")).ConfigureAwait(false));
        }
        catch (IOException)
        {
            return Usage();
        }

        var result = await InvokeOwnerAsync(controlPipe,
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerScheduleSetOperation,
                ZoneId: zoneId, DestinationResourceId: destinationId, DestinationRevision: destinationRevision,
                Provider: provider, Model: model, IntervalMinutes: intervalMinutes,
                ContentBase64: selectionBase64)).ConfigureAwait(false);

        if (!result.Success || !HasStatus(result.Reply, "schedule_enabled"))
        {
            WriteServiceError(result);
            return 4;
        }

        PrintSchedule(result.Reply);
        return 0;
    }

    /// <summary>Disables the owner's schedule, keeping its configuration.</summary>
    private static async Task<int> ScheduleDisableAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(
            ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerScheduleDisableOperation)).ConfigureAwait(false);

        if (!result.Success || !HasStatus(result.Reply, "schedule_disabled"))
        {
            WriteServiceError(result);
            return 4;
        }

        PrintSchedule(result.Reply);
        return 0;
    }

    /// <summary>Reports the stored schedule, or that none is configured.</summary>
    private static async Task<int> ScheduleStatusAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(
            ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerScheduleStatusOperation)).ConfigureAwait(false);

        if (result.Success && HasStatus(result.Reply, "schedule_absent"))
        {
            Console.WriteLine("SCHEDULE none");
            return 0;
        }

        if (!result.Success || !HasStatus(result.Reply, "schedule_status"))
        {
            WriteServiceError(result);
            return 4;
        }

        PrintSchedule(result.Reply);
        return 0;
    }

    /// <summary>
    /// Evaluates the owner's schedule once through the same policy the service's
    /// background pass uses: at most one bounded job when it is enabled and due.
    /// </summary>
    private static async Task<int> ScheduleRunAsync(CommandOptions options)
    {
        options.RequireOnly("--control-pipe");
        var result = await InvokeOwnerAsync(
            ControlPipe(options),
            new ServiceRequest(ServiceRequestHandler.CurrentProtocolVersion, ServiceRequestHandler.OwnerScheduleRunOperation)).ConfigureAwait(false);

        if (!result.Success || !HasStatus(result.Reply, "schedule_run"))
        {
            WriteServiceError(result);
            return 4;
        }

        if (result.Reply.TryGetProperty("scheduleRun", out var run))
        {
            Console.WriteLine(
                $"SCHEDULERUN outcome={JsonValueText(run, "outcome")} job={OptionalText(run, "jobId")} " +
                $"state={OptionalText(run, "jobState")} failure={OptionalText(run, "failureCode")} " +
                $"nextDue={OptionalText(run, "nextDueAtUtc")}");
        }
        return 0;
    }

    private static void PrintSchedule(JsonElement reply)
    {
        if (!reply.TryGetProperty("synthesisSchedule", out var schedule) || schedule.ValueKind != JsonValueKind.Object)
        {
            Console.WriteLine("SCHEDULE none");
            return;
        }

        var inputs = schedule.TryGetProperty("inputs", out var inputElements) && inputElements.ValueKind == JsonValueKind.Array
            ? string.Join(",", inputElements.EnumerateArray()
                .Select(input => JsonValueText(input, "resourceId") + "@" + JsonValueText(input, "revision")))
            : string.Empty;
        Console.WriteLine(
            $"SCHEDULE enabled={JsonValueText(schedule, "enabled")} intervalMinutes={JsonValueText(schedule, "intervalMinutes")} " +
            $"enabledAt={OptionalText(schedule, "createdAtUtc")} updatedAt={OptionalText(schedule, "updatedAtUtc")} " +
            $"provider={JsonValueText(schedule, "provider")} model={JsonValueText(schedule, "model")} " +
            $"destination={JsonValueText(schedule, "destinationResourceId")}@{JsonValueText(schedule, "destinationRevision")} " +
            $"zone={JsonValueText(schedule, "destinationZoneId")} level={JsonValueText(schedule, "targetLevel")} " +
            $"inputs={inputs} nextDue={OptionalText(schedule, "nextDueAtUtc")} lastRun={OptionalText(schedule, "lastRunAtUtc")} " +
            $"lastJob={OptionalText(schedule, "lastRunJobId")} lastOutcome={OptionalText(schedule, "lastRunOutcome")}");
    }

    private static void PrintJob(JsonElement reply)
    {
        if (reply.TryGetProperty("job", out var job))
        {
            PrintJobElement(job);
        }
    }

    private static void PrintJobElement(JsonElement job)
    {
        var id = JsonValueText(job, "id");
        var state = JsonValueText(job, "state");
        var provider = job.TryGetProperty("scope", out var scope) ? JsonValueText(scope, "provider") : "(none)";
        var model = scope.ValueKind == JsonValueKind.Object ? JsonValueText(scope, "model") : "(none)";
        var profile = scope.ValueKind == JsonValueKind.Object && scope.TryGetProperty("profile", out var p) ? p.GetString() : null;
        var profileStr = string.IsNullOrEmpty(profile) ? "" : $" profile={profile}";
        var selectionStr = PrintJobSelection(scope);
        var usageStr = job.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object
            ? $"in={JsonValueText(usage, "inputTokens")} out={JsonValueText(usage, "outputTokens")} cost={JsonValueText(usage, "costUsd")}"
            : "in=0 out=0 cost=0";
        var failure = job.TryGetProperty("failure", out var f) && f.ValueKind == JsonValueKind.Object
            ? $" fail={JsonValueText(f, "code")}: {JsonValueText(f, "message")}"
            : "";
        var proposalIds = job.TryGetProperty("outputProposalIds", out var proposals) && proposals.ValueKind == JsonValueKind.Array
            ? string.Join(",", proposals.EnumerateArray().Select(proposal => proposal.GetString()))
            : string.Empty;
        var annotationLinks = job.TryGetProperty("outputAnnotations", out var annotations) && annotations.ValueKind == JsonValueKind.Array
            ? string.Join(",", annotations.EnumerateArray().Select(annotation =>
                JsonValueText(annotation, "proposalId") + "=[" +
                (annotation.TryGetProperty("annotationIds", out var ids) && ids.ValueKind == JsonValueKind.Array
                    ? string.Join("|", ids.EnumerateArray().Select(id => id.GetString()))
                    : string.Empty) + "]"))
            : string.Empty;
        Console.WriteLine($"JOB id={id} state={state}{profileStr}{selectionStr} provider={provider} model={model} {usageStr} proposals=[{proposalIds}] annotations=[{annotationLinks}]{failure}");
    }

    /// <summary>
    /// The explicitly selected inputs of a job, each with the revision it is
    /// pinned to, plus the owner objective and requested level for a synthesis
    /// job. This is what the job is allowed to read: no query, no discovery.
    /// </summary>
    private static string PrintJobSelection(JsonElement scope)
    {
        if (scope.ValueKind != JsonValueKind.Object ||
            !scope.TryGetProperty("inputs", out var inputs) ||
            inputs.ValueKind != JsonValueKind.Array)
        {
            return string.Empty;
        }

        var pinned = inputs.EnumerateArray()
            .Select(input => JsonValueText(input, "resourceId") + "@" + JsonValueText(input, "revision") +
                "#" + JobInputKindText(input))
            .ToArray();
        var selection = " inputs=" + inputs.GetArrayLength().ToString(CultureInfo.InvariantCulture) +
            "[" + string.Join(",", pinned) + "]";
        if (scope.TryGetProperty("targetLevel", out var level) && level.ValueKind == JsonValueKind.String)
        {
            selection += " level=" + level.GetString();
        }

        if (scope.TryGetProperty("objective", out var objective) &&
            objective.ValueKind == JsonValueKind.String &&
            !string.IsNullOrEmpty(objective.GetString()))
        {
            selection += " objective=" + objective.GetString();
        }

        return selection;
    }
    private static string JobInputKindText(JsonElement input)
    {
        if (!input.TryGetProperty("kind", out var kind))
        {
            return "managedResource";
        }

        if (kind.ValueKind == JsonValueKind.String)
        {
            return kind.GetString() ?? "unknown";
        }

        if (kind.ValueKind == JsonValueKind.Number && kind.TryGetInt32(out var value))
        {
            return value switch
            {
                0 => "managedResource",
                1 => "workspaceFile",
                _ => "unknown"
            };
        }

        return "unknown";
    }

    // S9-T3 contextual CLI help. `owner --help` names every workflow group;
    // `owner <verb> --help` names the exact options of one command. Help is
    // local text: it starts no host, unlocks nothing and mints no authority.
    private static bool IsHelp(string value) =>
        string.Equals(value, "--help", StringComparison.Ordinal) ||
        string.Equals(value, "-h", StringComparison.Ordinal) ||
        string.Equals(value, "help", StringComparison.OrdinalIgnoreCase);

    private static int CommandHelp(string? verb)
    {
        var known = verb is not null && CommandHelpText(verb) is not null;
        if (verb is not null && !known)
        {
            Console.Error.WriteLine($"ERROR unknown_command: {verb}");
            Console.Error.WriteLine("HINT run `owner --help` for the command list or `owner help --command <verb>` for one command.");
            return 2;
        }

        if (verb is null)
        {
            Console.Error.WriteLine("Owner commands (run `owner <verb> --help` for one command; `owner help --command <verb>` is the same):");
            Console.Error.WriteLine("  vault: status|provision|unlock|recover|lock|upgrade|upgrade-with-recovery-code|rollback|rollback-with-recovery-code|health|audit|diagnostics|retention|backup|restore|restore-with-recovery-code|export");
            Console.Error.WriteLine("  workspace: workspace-status|workspace-tree|workspace-search|workspace-mkdir|workspace-import|workspace-revise|workspace-read|workspace-rename|workspace-move|workspace-copy|workspace-delete-preview|workspace-delete|workspace-restore|workspace-tombstones|workspace-anchor-create|workspace-anchor-list|workspace-index-status|workspace-index-rebuild|workspace-index-anchors|workspace-purge-preview|workspace-purge|workspace-export-preview|workspace-export");
            Console.Error.WriteLine("  document (top-level): open <file-id> — foreground loopback browser preview/edit of one workspace file at one content revision");
            Console.Error.WriteLine("  taxonomy: taxonomy — explain the cognitive facet vocabulary (local, no vault required)");
            Console.Error.WriteLine("  skills: skills install -- install one public agent skill pack from GitHub into a project (local: no vault, pipe or service required)");
            Console.Error.WriteLine("  capture: memory-create|memory-revise|memory-import|memory-read|read|write|source-create|source-revise|source-read|research-capture|research-read|feedback-create|feedback-read");
            Console.Error.WriteLine("  library: library|memory-read|source-read|research-read|relation-read|lifecycle-read|lifecycle-retained-read|cognitive-annotation-list|cognitive-annotation-query|cognitive-annotation-read|recall-read|review-list|review-record|index-status|index-rebuild");
            Console.Error.WriteLine("  review: cognitive-annotation-create|cognitive-annotation-correct|cognitive-annotation-accept|cognitive-annotation-reject|proposal-list|proposal-read|proposal-publish|proposal-reject|lifecycle-publish|lifecycle-reject|lifecycle-withdraw|lifecycle-repropose|lifecycle-question-resolve|lifecycle-question-reopen|relation-list|relation-read|relation-create|relation-accept|relation-reject|relation-unlink|relation-relink|declassify-preview|declassify-publish|declassify-proposal-publish");
            Console.Error.WriteLine("  sharing: catalog-preview|catalog-publish|catalog-list|catalog-withdraw|collections|collection-set|grants|grant|requests|request-preview|request-approve|request-reject|sessions|session|revoke-session|redeem (+ agent-mcp transport)");
            Console.Error.WriteLine("  sharing (workspace folders): workspace-share-preview|workspace-share-narrow|workspace-share-approve|workspace-share-reject|workspace-share-grants|workspace-share-revoke");
            Console.Error.WriteLine("  sharing (workspace context packs): workspace-context-pack-preview|workspace-context-pack-approve|workspace-context-pack-reject|workspace-context-pack-grants|workspace-context-pack-revoke");
            Console.Error.WriteLine("  sharing (workspace folder requests): workspace-requests|workspace-request-resolve");
            Console.Error.WriteLine("  sharing (workspace agent recall): workspace-agent-recall-preview|workspace-agent-recall-approve|workspace-agent-recall-reject|workspace-agent-recall-grants|workspace-agent-recall-revoke");
            Console.Error.WriteLine("  agent context: agent-context-pack|agent-workspace-recall|workspace-folder-request|workspace-request-status");
            Console.Error.WriteLine("  sources: collections|source-list|source-status|source-enroll|source-folder-enroll|source-folder-refresh-optin|source-folder-refresh-optout|source-relocate|source-revoke|source-ingest|source-pause|source-resume|source-refresh-optin|source-refresh-optout|source-raw-preservation-optin|source-raw-preservation-optout|source-preserved-record-read|source-refresh|source-mapping-submit|source-mapping-resolve|source-snapshot-list|source-snapshot-preserve|source-snapshot-read|source-snapshot-retain|source-snapshot-purge");
            Console.Error.WriteLine("  planning: lifecycle-create|lifecycle-validity-set|lifecycle-retain|lifecycle-intention-complete|lifecycle-intention-cancel|lifecycle-intention-supersede|lifecycle-intention-notify|lifecycle-intention-acknowledge|intentions|intention-trigger-set|intention-trigger-clear|intention-context-set|intention-context-disable|intention-schedule-run|recall-apply|purge-preview|purge-confirm|purge-resume");
            Console.Error.WriteLine("  models: provider-config|provider-status|job-create|job-start|job-cancel|job-status|job-list|job-ledger|schedule-set|schedule-disable|schedule-status|schedule-run");
            Console.Error.WriteLine("Owner service commands need --control-pipe <pipe>; taxonomy is local, and agent-scoped reads use --agent-pipe plus --session-file instead. Credentials are interactive prompts only, never options. Destructive or authority-minting acts print a frozen preview and require a typed confirmation.");
            return 2;
        }

        Console.Error.WriteLine(CommandHelpText(verb!));
        return 2;
    }
    private static string? CommandHelpText(string verb) => verb switch
    {
        "taxonomy" => "owner taxonomy: describe the six cognitive facets and safeguards locally; this command does not save classifications.",
        "skills" => "owner skills install --source github:<owner>/<repo>[@<ref>] --skill <name> --into <dir> [--overwrite true]: install one public agent skill pack (SKILL.md) from that repo's skills/ folder into <dir>/<name>/ (default ref main). Local only: no vault, no pipe, no service; refuses existing files without --overwrite true and non-skill downloads.",
        "open" => "open <file-id> --control-pipe <pipe> [--revision <n>] [--anchor-offset <bytes> --anchor-length <bytes> --anchor-sha256 <digest>] [--no-browser] [--lifetime-seconds <n>]: foreground loopback browser session for exactly one workspace file and content revision. An anchor must match the live revision and its exact byte-range digest; the browser starts at that selected location. Requires the unlocked vault; Ctrl+C, the explicit lifetime or lock ends reads/saves. UTF-8 markdown/CSV/JSONL/plain text is editable with explicit expected-revision save; other encodings/formats are shown read-only. No key, file path or general owner API reaches the browser.",
        "status" => "owner status --control-pipe <pipe>: vault state of the running shared host (locked/unlocked/uninitialized), plus format/rollback state. Read-only.",
        "provision" => "owner provision --control-pipe <pipe>: first-time vault setup. Prompts twice for the new passphrase (min 12 chars); prints the recovery key once — store it outside the vault.",
        "unlock" => "owner unlock --control-pipe <pipe>: prompts for the vault passphrase and unlocks this host (process memory only). Wrong key fails closed.",
        "recover" => "owner recover --control-pipe <pipe>: unlocks with the recovery key instead of the passphrase (same lock boundary).",
        "lock" => "owner lock --control-pipe <pipe>: drains in-flight private work, clears sessions/tokens/index keys and locks the vault.",
        "library" => "owner library --control-pipe <pipe> [--query text] [--zone-id Z] [--collection-id C] [--kind claim|observation|question|hypothesis|decision|lesson|procedure|synthesis|preference|intention] [--level l0|l1|l2|l3Plus] [--current all|current|history] [--from-utc ISO] [--to-utc ISO] [--as-of ISO] [--offset N] [--limit N] [--include-archived true]: ranked owner search page with snippets; full bodies stay on get-by-ID reads. Needs unlocked vault + materialized index (run index-rebuild when asked).",
        "memory-create" => "owner memory-create --control-pipe <pipe> --resource-id <id> --zone-id <zone> (--body text [--kind K --author user|assistant|tool|external --method directWrite|verbatimExtract|paraphrase|synthesis --evidence unverified|reportedSource|userConfirmed|experimentalObservation --level l0|l1|l2|l3Plus --title T --occurred-utc ISO --project P --environment E --version V --cite id@rev[:start-end],...] | --input-file <draft.json>): capture one memory item. Friendly options build the draft; the file form carries the exact draft JSON (advanced, owner-owned).",
        "memory-revise" => "owner memory-revise --control-pipe <pipe> --resource-id <id> --zone-id <zone> --expected-revision <live> (--body ... same as memory-create ... | --input-file <draft.json>): revision-gated rewrite. A stale --expected-revision fails closed; nothing is overwritten.",
        "memory-import" => "owner memory-import --control-pipe <pipe> --resource-id <id> --zone-id <zone> --expected-revision <live-or-0> --input-file <envelope.json>: explicit stored-envelope import (owner-owned file); ID/zone must match and the revision gate still applies.",
        "memory-read" => "owner memory-read --control-pipe <pipe> --resource-id <id> [--resource-revision N]: exact stored item with evidence/citations/current-history detail.",
        "read" => "owner read --control-pipe <pipe> --resource-id <id> [--output-file <new-file>]: raw canonical bytes (stdout, or create-only file).",
        "write" => "owner write --control-pipe <pipe> --resource-id <id> --zone-id <zone> --expected-revision <live> --input-file <bytes>: raw canonical write (advanced; prefer memory-create/memory-revise).",
        "source-create" => "owner source-create --control-pipe <pipe> --resource-id <id> --zone-id <zone> (--title T --locator L --version V --availability available|unavailable|unknown [--author role] [--method M]... | --input-file <draft.json>): register source metadata.",
        "source-revise" => "owner source-revise --control-pipe <pipe> --resource-id <id> --zone-id <zone> --expected-revision <live> (same inputs as source-create): revision-gated metadata edit.",
        "source-read" => "owner source-read --control-pipe <pipe> --resource-id <id> [--resource-revision N]: registered source metadata.",
        "source-folder-enroll" => "owner source-folder-enroll --control-pipe <pipe> --folder <absolute-path> --zone-id <zone> --format <format> --format-version <N> --recursive true|false --include-globs <glob[,glob...]> --exclude-globs <glob[,glob...]|none> [--raw-preservation-until-utc <UTC>]: preview one bounded folder enumeration, then type ENROLL once to add the exact member metadata to the canonical source registry and encrypted source allowlist. The optional retention explicitly opts every newly enrolled member into raw-byte preservation through that UTC deadline; omission stays reference-only. Included locator paths use the existing source-registry limit of 512 characters. The format mapping applies to every included file; membership changes require separate folder refresh consent.",
        "source-folder-refresh-optin" => "owner source-folder-refresh-optin --control-pipe <pipe> --folder-id <id>: explicitly allow the shared manual/background refresh pass to read and admit current and future matching regular files within the stored root/include/exclude and reparse/final-path boundaries. Default is off; enrollment confirmation alone is not refresh consent. Per-source pause, revoke, and opt-out remain vetoes; lock and folder opt-out stop reads.",
        "source-folder-refresh-optout" => "owner source-folder-refresh-optout --control-pipe <pipe> --folder-id <id>: stop manual/background refresh for this folder without changing member consent, membership, or saved canonical/history data.",
        "source-status" => "owner source-status --control-pipe <pipe> --source-id <id>: reports availability, preservation, interpretation and derivation independently, plus offsets/diagnostics and preserved byte descriptors. Reference-only exact reads remain source-dependent.",
        "source-ingest" => "owner source-ingest --control-pipe <pipe> --source-id <id>: interpret supported records, preserve complete unsupported records only after explicit preservation opt-in, and report checkpoint/facets.",
        "source-raw-preservation-optin" => "owner source-raw-preservation-optin --control-pipe <pipe> --source-id <id> --retain-until-utc <UTC>: explicit owner consent to retain future unsupported original bytes encrypted in this source's journal through the deadline.",
        "source-raw-preservation-optout" => "owner source-raw-preservation-optout --control-pipe <pipe> --source-id <id>: stop preserving future records; already preserved records remain subject to their stored retention deadlines.",
        "source-preserved-record-read" => "owner source-preserved-record-read --control-pipe <pipe> --source-id <id> --offset <byte-offset> --output-file <new-file>: export one encrypted, owner-preserved exact byte span to a new file after the owner vault is unlocked. Never writes record bytes to stdout.",
        "research-capture" => "owner research-capture --control-pipe <pipe> --resource-id <id> --zone-id <zone> (--text text [--title T --source-url U --source-author A --source-date ISO] | --input-file <utf8.txt>): persist verbatim text encrypted before any structuring. Never fetches the URL.",
        "research-read" => "owner research-read --control-pipe <pipe> --resource-id <id> [--resource-revision N] [--output-file <new-file>]: exact captured text.",
        "feedback-create" => "owner feedback-create --control-pipe <pipe> --resource-id <fb-id> --zone-id <zone> --target <item-or-source-id@rev> --kind useful|wrong|stale [--note text] [--method M] | --input-file <draft.json>: append-only verdict on a seen target; never edits the target.",
        "feedback-read" => "owner feedback-read --control-pipe <pipe> --resource-id <fb-id> [--resource-revision N]: stored feedback record.",
        "proposal-list" => "owner proposal-list --control-pipe <pipe>: pending proposal inbox (ID/revision/zone only).",
        "proposal-read" => "owner proposal-read --control-pipe <pipe> --resource-id <prop-id> [--resource-revision N]: pending proposal with proposed content and citation review.",
        "proposal-publish" => "owner proposal-publish --control-pipe <pipe> --resource-id <prop-id> --resource-revision <rev> (--body ... same attribution as proposal-read plus --title/--project/--environment/--version/--cite ... | --input-file <reviewed-draft.json>): publish the reviewed content. Attribution must equal the proposal; a stale revision fails closed. Prints the written item + publication state.",
        "proposal-reject" => "owner proposal-reject --control-pipe <pipe> --resource-id <prop-id> --resource-revision <rev> --reason text: reject with rationale; the proposal content is recorded as the rejected review item, the revise subject is untouched.",
        "relation-create" => "owner relation-create --control-pipe <pipe> --resource-id <rel-id> --zone-id <zone> --input-file <draft.json>: explicit typed link with provenance; use workspaceFile/workspaceFolder/workspacePassage endpoints with workspacePin SHA-256 and (for folders) treeRevision. origin=importedFileLink or aiSuggestion always remains proposed; embeddings do not create supports edges.",
        "relation-accept" => "owner relation-accept --control-pipe <pipe> --resource-id <rel-id> --expected-revision <live> [--reason text]: accept a proposed link; workspace acts require a reason and record the revision precondition/history.",
        "relation-reject" => "owner relation-reject --control-pipe <pipe> --resource-id <rel-id> --expected-revision <live> --reason text: reject with rationale (use --input-file for exact transition JSON).",
        "relation-unlink" => "owner relation-unlink --control-pipe <pipe> --resource-id <rel-id> --expected-revision <live> --reason text: retract with rationale.",
        "relation-relink" => "owner relation-relink --control-pipe <pipe> --resource-id <rel-id> --expected-revision <live> [--reason text]: restore to proposed; workspace acts require a reason and record history.",
        "relation-read" => "owner relation-read --control-pipe <pipe> --resource-id <rel-id> [--resource-revision N]: inspect typed endpoints, origin, provenance, history and computed review state.",
        "relation-list" => "owner relation-list --control-pipe <pipe> [--workspace-node-id <file-or-folder-id>]: every relation, or the explicit file/folder/passage endpoint neighborhood, with live revision, provenance, history and computed review state; passage endpoints match their file id, and folder membership does not expand.",
        "cognitive-annotation-create" => "owner cognitive-annotation-create --control-pipe <pipe> --file-id <workspace-file-id> --input-file <draft.json>: create an encrypted annotation for one existing live workspace anchor; JSON supplies anchorId, optional facets/kind/author/creationMethod/evidence/level, and suggestion=true creates a pending AI suggestion. Omitted classification axes stay Unknown.",
        "cognitive-annotation-list" => "owner cognitive-annotation-list --control-pipe <pipe>: list annotation IDs, live revisions and zones without reading annotation contents.",
        "cognitive-annotation-query" => "owner cognitive-annotation-query --control-pipe <pipe> [--facet world|experience|opinion|habit|intention|action-effect] [--kind claim|observation|question|hypothesis|decision|lesson|procedure|synthesis|preference|intention|unknown] [--review-status pending|accepted|rejected|unknown] [--origin owner|ai-suggestion|unknown] [--source-availability available|unavailable|unknown]: AND-filters annotations and reports exact annotation/source revisions, facet/kind, origin/review, author/executor/evidence, anchor range/digest/state and availability; no passage text is copied.",
        "cognitive-annotation-read" => "owner cognitive-annotation-read --control-pipe <pipe> --resource-id <ann-id> [--resource-revision N]: show one annotation, its review/history and exact pinned anchor; a revised or deleted source is reported stale/unavailable, never rebound.",
        "cognitive-annotation-correct" => "owner cognitive-annotation-correct --control-pipe <pipe> --resource-id <ann-id> --expected-revision <live> --input-file <correction.json>: change only supplied facets/kind/author/creationMethod/evidence/level fields; omitted fields, including Unknown axes, stay unchanged. A stale revision is refused.",
        "cognitive-annotation-accept" => "owner cognitive-annotation-accept --control-pipe <pipe> --resource-id <ann-id> --expected-revision <live> [--reason text]: accept one pending AI suggestion as an owner review act; AI origin remains recorded.",
        "cognitive-annotation-reject" => "owner cognitive-annotation-reject --control-pipe <pipe> --resource-id <ann-id> --expected-revision <live> --reason text: reject one pending AI suggestion with a reason. A stale revision is refused.",
        "lifecycle-create" => "owner lifecycle-create --control-pipe <pipe> --resource-id <subject> [--reason text --method M] | --input-file <draft.json>: create the subject lifecycle record (proposal state).",
        "lifecycle-read" => "owner lifecycle-read --control-pipe <pipe> --resource-id <subject> [--resource-revision N]: states, history and retained revisions.",
        "lifecycle-retained-read" => "owner lifecycle-retained-read --control-pipe <pipe> --resource-id <subject> --resource-revision <rev>: archived historical revision.",
        "lifecycle-publish" => "owner lifecycle-publish --control-pipe <pipe> --resource-id <subject> --expected-revision <live> [--reason text]: record a publication decision.",
        "lifecycle-reject" => "owner lifecycle-reject --control-pipe <pipe> --resource-id <subject> --expected-revision <live> [--reason text]: record a rejection.",
        "lifecycle-withdraw" => "owner lifecycle-withdraw --control-pipe <pipe> --resource-id <subject> --expected-revision <live> --reason text: undo a publish (same record changes state; no second copy).",
        "lifecycle-repropose" => "owner lifecycle-repropose --control-pipe <pipe> --resource-id <subject> --expected-revision <live> --reason text: undo a rejection back to proposal.",
        "lifecycle-question-resolve" => "owner lifecycle-question-resolve --control-pipe <pipe> --resource-id <question> --expected-revision <live> [--reason text]: resolve an open question (addresses only; an answer never auto-resolves).",
        "lifecycle-question-reopen" => "owner lifecycle-question-reopen --control-pipe <pipe> --resource-id <question> --expected-revision <live> [--reason text]: reopen a resolved question.",
        "lifecycle-intention-complete" => "owner lifecycle-intention-complete --control-pipe <pipe> --resource-id <intention> --expected-revision <live> [--reason text]: mark done (acknowledged != completed).",
        "lifecycle-intention-cancel" => "owner lifecycle-intention-cancel --control-pipe <pipe> --resource-id <intention> --expected-revision <live> [--reason text]: cancel.",
        "lifecycle-intention-supersede" => "owner lifecycle-intention-supersede --control-pipe <pipe> --resource-id <intention> --expected-revision <live> [--reason text --replacement <id>]: supersede toward a replacement.",
        "lifecycle-intention-notify" => "owner lifecycle-intention-notify --control-pipe <pipe> --resource-id <intention> --expected-revision <live> [--reason text]: record a due notification.",
        "lifecycle-intention-acknowledge" => "owner lifecycle-intention-acknowledge --control-pipe <pipe> --resource-id <intention> --expected-revision <live> [--reason text]: acknowledge without completing.",
        "lifecycle-validity-set" => "owner lifecycle-validity-set --control-pipe <pipe> --resource-id <subject> --expected-revision <live> [--reason text]: set validity window (use --input-file for exact stamps).",
        "lifecycle-retain" => "owner lifecycle-retain --control-pipe <pipe> --resource-id <subject> --expected-revision <live> [--reason text]: retain the revision into the archive.",
        "intentions" => "owner intentions --control-pipe <pipe>: scheduled intentions (due/notified/acknowledged, context triggers) as the service reported them.",
        "intention-trigger-set" => "owner intention-trigger-set --control-pipe <pipe> --resource-id <intention> --due-at <ISO-with-offset> [--expected-lifecycle-revision N]: one-time due instant (exact instant, never a guessed local time).",
        "intention-trigger-clear" => "owner intention-trigger-clear --control-pipe <pipe> --resource-id <intention> [--expected-lifecycle-revision N]: clear the due instant.",
        "intention-context-set" => "owner intention-context-set --control-pipe <pipe> --resource-id <intention> (--project P [--task T] | --task T) [--expected-lifecycle-revision N]: explicit project/task trigger matched only by an explicit brief context.",
        "intention-context-disable" => "owner intention-context-disable --control-pipe <pipe> --resource-id <intention> [--expected-lifecycle-revision N]: disable the context trigger.",
        "intention-schedule-run" => "owner intention-schedule-run --control-pipe <pipe>: evaluate due triggers once (records at most the due notifications).",
        "catalog-preview" => "owner catalog-preview --control-pipe <pipe> --catalog-id <cid> --label text --description text --resource-id <id>: what publication would store (mutates nothing). Only this exact label/description becomes public.",
        "catalog-publish" => "owner catalog-publish --control-pipe <pipe> --catalog-id <cid> --label text --description text --resource-id <id>: publish after typed PUBLISH. The private mapping stays encrypted.",
        "catalog-list" => "owner catalog-list --control-pipe <pipe>: published catalog entries.",
        "catalog-withdraw" => "owner catalog-withdraw --control-pipe <pipe> --catalog-id <cid>: withdraw (already delivered copies cannot be recalled).",
        "collections" => "owner collections --control-pipe <pipe>: owner selection metadata (organization only, never authority).",
        "collection-set" => "owner collection-set --control-pipe <pipe> --collection-id <cid> --resource-ids <id,...>: save exact membership after typed SET.",
        "grants" => "owner grants --control-pipe <pipe>: issued scope grants (frozen IDs/revisions/operations/expiry).",
        "grant" => "owner grant --control-pipe <pipe> (--zone-id Z | --collection-id C | --resource-ids id,...) [--operations ...] [--destination-resource-ids ...] --expires-at-utc <UTC-ISO> [--provider P --model M --max-cost-usd N] --handoff-file <new-file>: frozen scope preview, then typed ISSUE mints the one-time token into the encrypted handoff.",
        "workspace-share-preview" => "owner workspace-share-preview --control-pipe <pipe> --folder-id <live-folder-id> --expires-at-utc <UTC-ISO> [--exclude-folder-ids <folder-id,...>] [--operations workspace.file.read[,provider.egress] --provider P --model M --max-cost-usd N]: preview every exact file id/revision/length/digest and folder/exclusion identity; provider egress is included only when explicitly requested in this same approval. Names are not published; preview does not mint authority.",
        "workspace-share-narrow" => "owner workspace-share-narrow --control-pipe <pipe> --preview-id <id> --exclude-folder-ids <folder-id,...>: add identity-based descendant exclusions only; the prior preview is consumed and a new exact snapshot is returned. Tree/policy drift refuses stale.",
        "workspace-share-approve" => "owner workspace-share-approve --control-pipe <pipe> --preview-id <id> --handoff-file <new-file>: after typed APPROVE, issue the exact frozen scope and write the opaque bearer only through the existing owner-protected handoff; output redacts the bearer.",
        "workspace-share-reject" => "owner workspace-share-reject --control-pipe <pipe> --preview-id <id>: after typed REJECT, discard the pending preview without creating a grant.",
        "workspace-share-grants" => "owner workspace-share-grants --control-pipe <pipe>: inspect issued workspace scopes with pinned/current revisions, stale/available status, exclusions, operations, expiry and egress.",
        "workspace-share-revoke" => "owner workspace-share-revoke --control-pipe <pipe> --grant-id <32-hex>: after typed REVOKE, withdraw the folder grant and invalidate its active workspace sessions.",
        "workspace-context-pack-preview" => "owner workspace-context-pack-preview --control-pipe <pipe> --selection-json <WorkspaceContextPackSelection JSON> --expires-at-utc <UTC-ISO>: preview exact file revisions/digests, passage byte anchors and selected accepted/current relation metadata; preview binds policy/unlock/tree generations and discloses the complete in-scope set.",
        "workspace-context-pack-approve" => "owner workspace-context-pack-approve --control-pipe <pipe> --preview-id <id> --handoff-file <new-file>: after typed APPROVE, issue only the frozen context-pack scope and write the opaque bearer through the protected handoff.",
        "workspace-context-pack-reject" => "owner workspace-context-pack-reject --control-pipe <pipe> --preview-id <id>: after typed REJECT, discard the pending context-pack preview.",
        "workspace-context-pack-grants" => "owner workspace-context-pack-grants --control-pipe <pipe>: inspect exact frozen context-pack selections and grant lifecycle metadata.",
        "workspace-context-pack-revoke" => "owner workspace-context-pack-revoke --control-pipe <pipe> --grant-id <32-hex>: after typed REVOKE, withdraw the context-pack grant and invalidate its sessions.",
        "workspace-requests" => "owner workspace-requests --control-pipe <pipe>: list the non-authoritative workspace folder request ID, stable folder ID, purpose, submission time and state.",
        "workspace-request-resolve" => "owner workspace-request-resolve --control-pipe <pipe> --request-id <id>: after typed RESOLVE, record owner review only; this does not issue a workspace.file.read grant.",
        "workspace-agent-recall-preview" => "owner workspace-agent-recall-preview --control-pipe <pipe> --selection-json <WorkspaceAgentRecallSelection JSON> --expires-at-utc <UTC-ISO>: preview the exact cognitive, hybrid and/or relation operation subset and every selected annotation/file/index/relation endpoint pin.",
        "workspace-agent-recall-approve" => "owner workspace-agent-recall-approve --control-pipe <pipe> --preview-id <id> --handoff-file <new-file>: after typed APPROVE, issue the exact frozen workspace.agent.recall selection through the protected token handoff.",
        "workspace-agent-recall-reject" => "owner workspace-agent-recall-reject --control-pipe <pipe> --preview-id <id>: after typed REJECT, discard the pending workspace.agent.recall preview.",
        "workspace-agent-recall-grants" => "owner workspace-agent-recall-grants --control-pipe <pipe>: inspect exact workspace.agent.recall operation subsets, pins and grant lifecycle metadata.",
        "workspace-agent-recall-revoke" => "owner workspace-agent-recall-revoke --control-pipe <pipe> --grant-id <32-hex>: after typed REVOKE, withdraw the recall grant and invalidate its active sessions.",
        "requests" => "owner requests --control-pipe <pipe>: pending agent access requests.",
        "request-preview" => "owner request-preview --control-pipe <pipe> --request-id <rid>: exact body/revisions/raw-source scope/provider-context the owner would approve (attached console only; redirected output is refused so bodies are never piped to disk). Narrowing happens on request-approve, which only shrinks the previewed scope.",
        "request-approve" => "owner request-approve --control-pipe <pipe> --request-id <rid> --preview-id <pid> [--resource-ids ... --operations ... --destination-resource-ids ...] --expires-at-utc <UTC-ISO> [--provider P --model M --max-cost-usd N] --handoff-file <new-file>: mint only the narrowed exact scope after typed APPROVE (narrowing only shrinks the previewed scope; anything wider fails closed). Pass the previewed operations you approve: omitting --operations narrows to resource.read, and the service refuses that as request_invalid when the request asked for other operations.",
        "request-reject" => "owner request-reject --control-pipe <pipe> --request-id <rid>: decline after typed REJECT; the request stays pending until then.",
        "sessions" => "owner sessions --control-pipe <pipe> [--session-id <32-hex>]: inspect live session IDs, grants, operations, egress and exact pinned workspace member IDs/revisions; pass --session-id to show one session, then use revoke-session to revoke it.",
        "session" => "owner session --agent-pipe <pipe> --session-file <file>: inspect one redeemed session (allow/deny decision helper is `authorize`).",
        "revoke-session" => "owner revoke-session --control-pipe <pipe> --session-id <32-hex>: revoke one live session; further calls fail closed (cached plaintext is not recalled).",
        "redeem" => "owner redeem --agent-pipe <pipe> --handoff-file <file> --session-file <new-file>: redeem the one-time handoff into a short session (atomic; replayed/expired/revoked/locked fails closed).",
        "index-status" => "owner index-status --control-pipe <pipe>: materialized generation fingerprint/rows/staleness. Read-only.",
        "index-rebuild" => "owner index-rebuild --control-pipe <pipe>: explicit full rebuild from canonical (interrupted rebuild publishes nothing).",
        "workspace-index-status" => "owner workspace-index-status --control-pipe <pipe>: authenticated status of the encrypted workspace passage/vector generation; reports stale and unsupported-file coverage.",
        "workspace-index-rebuild" => "owner workspace-index-rebuild --control-pipe <pipe> --model-directory <local-pinned-e5-directory>: explicit full rebuild from the current encrypted workspace; refuses missing/invalid local model assets and publishes only after the source snapshot remains current.",
        "workspace-index-anchors" => "owner workspace-index-anchors --control-pipe <pipe> --file-id <id> --revision <n> [--offset N --limit N]: read a bounded page of exact encrypted-generation source byte/revision anchors (default offset 0, limit 64).",
        "recall-apply" => "owner recall-apply --control-pipe <pipe> --resource-id <id> --act demote|pin|archive|restore [--reason text]: how the item is offered; never its content/evidence/revision/scope.",
        "recall-read" => "owner recall-read --control-pipe <pipe> --resource-id <id>: the recall decision and act history.",
        "purge-preview" => "owner purge-preview --control-pipe <pipe> --resource-id <id> --resource-revision <rev> --reason text: exact impacted canonical set a confirm would delete (a reason is required for the ledger).",
        "purge-confirm" => "owner purge-confirm --control-pipe <pipe> --purge-id <N-hex> --resource-id <id> --resource-revision <rev> --target-zone <zone> --target-kind <kind> --impacted <id|rev|kind|reason,...> --live-generation N [--catalog-ids ...] --reason text: rebind the exact previewed set after typed PURGE. Retained backups keep ciphertext until their own retention.",
        "purge-resume" => "owner purge-resume --control-pipe <pipe> --purge-id <N-hex>: resume a confirmed-but-incomplete purge.",
        "review-list" => "owner review-list --control-pipe <pipe>: read-only lifecycle/source attention queue plus pending AI-origin passage annotations; inspect and decide annotations with cognitive-annotation-read/correct/accept/reject.",
        "review-record" => "owner review-record --control-pipe <pipe> --resource-id <id> --reason text: record that the owner looked (content/evidence/citations/states unchanged).",
        "provider-config" => "owner provider-config --control-pipe <pipe> --provider <p> --model <m> [--base-url <url>|auto] [--api-key-stdin true]: save egress settings. The API key is a non-echo secure prompt by default (never an option value, argv, environment variable or plaintext file); --api-key-stdin true reads one line from redirected standard input for an automated owner run.",
        "provider-status" => "owner provider-status --control-pipe <pipe>: configured provider/model/endpoint + frozen caps. Never the key.",
        "job-create" => "owner job-create --control-pipe <pipe> --zone-id <zone> --destination-id <id> --destination-revision <rev> --provider <p> --model <m> [--max-cost-usd N] [--profile name] (--source-id <id> --source-revision <rev> | --input-file <selection.json>): bounded job with exact input revisions. Selection JSON may identify a live encrypted workspace file with kind workspaceFile; the default kind is managedResource. AI results remain pending owner-review proposals and, for workspace passages, pending anchored annotations.",
        "job-start" => "owner job-start --control-pipe <pipe> --job-id <id>: run to completed/failed/cancelled (exit 5 unless completed). No provider call without consent/budget.",
        "job-cancel" => "owner job-cancel --control-pipe <pipe> --job-id <id>: cancel a queued job (releases its reservation; sends nothing).",
        "job-status" => "owner job-status --control-pipe <pipe> --job-id <id>: real state, recorded scope, usage/failure.",
        "job-list" => "owner job-list --control-pipe <pipe>: recorded jobs.",
        "job-ledger" => "owner job-ledger --control-pipe <pipe>: spend ledger (historical reservation + rolling spend + entries).",
        "schedule-set" => "owner schedule-set --control-pipe <pipe> --interval-minutes N --zone-id <zone> --destination-id <id> --destination-revision <rev> --provider <p> --model <m> --input-file <selection.json>: enable the synthesis schedule from the explicit selection draft.",
        "schedule-disable" => "owner schedule-disable --control-pipe <pipe>: disable, keeping the configuration.",
        "schedule-status" => "owner schedule-status --control-pipe <pipe>: stored schedule or `SCHEDULE none`.",
        "schedule-run" => "owner schedule-run --control-pipe <pipe>: evaluate once (at most one bounded job when enabled and due).",
        "health" => "owner health --control-pipe <pipe>: vault/index/provider/spend/log health (unlocked only; never bodies/titles/credentials/tokens).",
        "audit" => "owner audit --control-pipe <pipe> [--limit N]: who acted, on what, how it ended, cost and error code (unlocked only).",
        "diagnostics" => "owner diagnostics --control-pipe <pipe> [--limit N]: recorded failures with the owner-facing next action (unlocked only).",
        "retention" => "owner retention --control-pipe <pipe> --retention-days N --max-records N [--purge-log true]: apply one retention choice (unlocked only).",
        "backup" => "owner backup --control-pipe <pipe> --output-file <new-file>: one encrypted snapshot of canonical records, owner states, the workspace tree, retained original bytes, tombstones and the durable purge ledger (never the data key/credential/token/session/readable content).",
        "restore" => "owner restore --control-pipe <pipe> --backup-file <file> --target-directory <not-yet-existing-dir>: clean restore with the passphrase (secure prompt), including the workspace tree/ids/metadata/anchors/retained revisions/tombstones and the durable purge ledger, which is re-applied so an older backup cannot resurrect purged identities. A backup written before the workspace existed restores no workspace. Wrong key/tamper writes nothing. Restored vault carries no live authority; the index needs index-rebuild.",
        "restore-with-recovery-code" => "owner restore-with-recovery-code --control-pipe <pipe> --backup-file <file> --target-directory <not-yet-existing-dir>: same restore with the recovery key.",
        "export" => "owner export --control-pipe <pipe> --resource-ids <id,...> --output-file <new-file> [--include-relations true] [--include-lifecycle-states true]: explicit readable plaintext copy of exactly the selected records (create-only; cannot be revoked afterwards). Citations outside the scope are withheld whole.",
        "workspace-status" => "owner workspace-status --control-pipe <pipe>: committed workspace state (ready/uninitialized), format/schema versions, tree revision and counts. An unreadable or newer workspace is refused, never shown as empty.",
        "workspace-tree" => "owner workspace-tree --control-pipe <pipe>: every logical folder/file with stable id, parent, exact name, tree revision and (for files) the latest content revision, bytes and SHA-256. Names print as JSON strings.",
        "workspace-search" => "owner workspace-search --control-pipe <pipe> --query <text> [--folder-id <live-folder-id>] [--format text|json] [--hybrid true [--field name|path|heading|content] [--current current|history|all] [--content-date-from YYYY-MM-DD --content-date-to YYYY-MM-DD] [--offset N --limit N] [--model-directory <pinned-local-E5-directory>] [--purpose auto|experience|temporal|intention|action-effect|general [--include-archived true|false]] [--open-rank N [--open-browser true|false]]]: hybrid search keeps literal matches distinct from unconfirmed semantic candidates; purpose-aware results add exact-revision regions, representative hits, stored annotation/lifecycle state and selection reasons. Archived annotations are excluded by default; this option reveals them only to the owner. Content-date bounds inspect dates in anchored source evidence and are not event or recorded timestamps; missing lifecycle stamps remain unknown. Mentions/reminders/acknowledgements do not complete an intention, and action/effect association does not prove causality. --open-rank opens only that returned current hit at its exact source revision and byte anchor when present; --open-browser false prints the foreground document URL without launching a browser.",
        "workspace-mkdir" => "owner workspace-mkdir --control-pipe <pipe> --parent-id <id|root> --name <exact-name> --expected-tree-revision <n>: create one logical folder at the tree revision you last saw. Revision 0 initializes an empty workspace. Sibling names are compared ordinals, case-sensitively.",
        "workspace-import" => "owner workspace-import --control-pipe <pipe> --parent-id <id|root> [--name <exact-name>] --input-file <file> --expected-tree-revision <n>: store the file's exact original bytes (empty and non-UTF-8 included) as content revision 1 under your structural precondition. Defaults to the source file name; an unrepresentable name or an occupied sibling name is refused, never renamed or overwritten.",
        "workspace-revise" => "owner workspace-revise --control-pipe <pipe> --file-id <id> --expected-content-revision <live> --input-file <file>: store the exact bytes as the next retained content revision. A stale revision is refused; earlier revisions stay readable.",
        "workspace-read" => "owner workspace-read --control-pipe <pipe> --file-id <id> [--revision N] [--output-file <new-file>]: exact original bytes (stdout, or create-only file). No revision reads the latest; a positive revision reads that retained revision.",
        "workspace-rename" => "owner workspace-rename --control-pipe <pipe> --node-id <id> --name <exact-name> --expected-tree-revision <n> --expected-node-revision <n>: rename one live file or folder in place. The id, parent, descendants, bytes and anchors are untouched; an occupied sibling name is refused. A tombstone must be restored first.",
        "workspace-move" => "owner workspace-move --control-pipe <pipe> --node-id <id> --parent-id <id|root> --expected-tree-revision <n> --expected-node-revision <n>: move one live file or folder to a live folder. The id, descendants, bytes and anchors are untouched; a cycle, a file destination or an occupied destination name is refused.",
        "workspace-copy" => "owner workspace-copy --control-pipe <pipe> --node-id <id> --parent-id <id|root> [--name <exact-name>] --expected-tree-revision <n>: copy one file or one folder subtree under fresh ids. Each copied file starts its own content revision 1 from the source's latest bytes; no anchor, grant or cross-document reference is copied. Copying a folder into its own subtree is refused.",
        "workspace-delete-preview" => "owner workspace-delete-preview --control-pipe <pipe> --node-id <id>: list exactly what a delete would tombstone at the current revision (folder descendants included) and print the confirmation token that binds the delete to this preview. Changes nothing.",
        "workspace-delete" => "owner workspace-delete --control-pipe <pipe> --node-id <id> --expected-tree-revision <n> --expected-node-revision <n> --preview <token>: reversible encrypted tombstone of the selected node and, for a folder, its previewed descendants. Identity, names, bytes and anchors are retained; relations become unavailable. A stale revision or a preview token that no longer matches is refused.",
        "workspace-restore" => "owner workspace-restore --control-pipe <pipe> --node-id <id> --expected-tree-revision <n>: restore the whole deletion group that tombstone belongs to, with its original ids and bytes, only into locations that are still unoccupied and whose parent is live. Otherwise refused.",
        "workspace-tombstones" => "owner workspace-tombstones --control-pipe <pipe>: every retained encrypted tombstone with its id, kind, former parent/name, deletion group and revisions. Restoring the deleted path is not resurrected by a new file: a new file at that path has its own id.",
        "workspace-anchor-create" => "owner workspace-anchor-create --control-pipe <pipe> --file-id <id> --expected-content-revision <live> --offset <n> --length <n> --expected-tree-revision <n>: pin a citation anchor to that exact byte range of the file's current content revision, recording the range digest and no path. A later replacement marks it stale at its original revision instead of rebinding it.",
        "workspace-anchor-list" => "owner workspace-anchor-list --control-pipe <pipe> --file-id <id>: anchors of one live file with their pinned content revision, range, digest and state (live/stale). A deleted file's relations are unavailable until it is restored.",
        "workspace-purge-preview" => "owner workspace-purge-preview --control-pipe <pipe> --node-id <id>: exact tombstone deletion group and retained bytes/anchors an irreversible purge would erase, its backup limit and the binding token. Lives-only nodes are refused; nothing is written.",
        "workspace-purge" => "owner workspace-purge --control-pipe <pipe> --node-id <id> --expected-tree-revision <n> --preview <token> --confirm PURGE --reason <text>: permanently remove the previewed tombstone group from this vault, record the owner's reason and every purged id in the vault's encrypted purge ledger that later backups carry, and refuse a stale preview. Backups/exports from before the purge are disclosed, not recalled.",
        "workspace-export-preview" => "owner workspace-export-preview --control-pipe <pipe> --node-id <id> [--content-revision N] --destination <new-absolute-path>: exactly what a plaintext export would write outside the vault — every file at the retained revision it would pin, every folder, the in-scope anchors, the new destination directory, the versioned metadata document and the binding token. Files outside the selected scope, citations of them and the selected node's parent identity are not included. Changes nothing.",
        "workspace-export" => "owner workspace-export --control-pipe <pipe> --node-id <id> [--content-revision N] --destination <new-absolute-path> --preview <token> --confirm EXPORT: write exactly the previewed scope as plaintext original bytes plus a versioned metadata document, into one new destination directory. Create-only: an existing entry or unrelated file is never overwritten, and a stale preview, changed destination, tombstone, lock or unsupported logical name refuses with nothing written. The copy lives outside the vault and cannot be revoked by a later lock, delete or purge.",
        "migration-preview" => "owner migration-preview --control-pipe <pipe>: write-free owner preview of every legacy record with exact digest/length/zone, family, destination, eligibility and reason; discloses zone-independent destination semantics, ineligible records and the required verified encrypted pre-migration backup, and returns a binding token. Offers no declassification and mints no grant.",
        "migration-execute" => "owner migration-execute --control-pipe <pipe> --preview <token> --backup-file <verified-encrypted-backup> --confirm MIGRATE: transfer exactly the freshly previewed eligible originals into the encrypted workspace with an encrypted legacy-id reverse map. Requires the fresh token, typed MIGRATE and a consistent verified pre-migration backup; stale state, missing confirmation/backup, ineligible records, wrong key/tamper or over-cap bytes refuse with nothing written. Touches no grant, catalog, session or token.",
        "migration-report" => "owner migration-report --control-pipe <pipe>: read-only owner view of the encrypted legacy-id to workspace-id reverse map (node id, content revision, length and digest of each migrated original).",
        "migration-resume" => "owner migration-resume --control-pipe <pipe> --preview <token> --confirm RESUME: crash-safe resume after an interrupted migration. Re-derives the previewed state, binds an exact-byte destination that was already written into the encrypted reverse map, creates any remaining eligible originals and re-verifies completed entries without a write. An occupied destination with different bytes, a stale preview or a wrong confirmation refuses with nothing adopted or overwritten. No grant, token or session is touched; rollback remains the separate whole-vault restore.",
        "migration-purge-preview" => "owner migration-purge-preview --control-pipe <pipe> --legacy-id <id>: write-free owner preview of the closed cross-representation purge impact for one migrated original (workspace node/revisions, legacy snapshot, map entry, canonical derivatives, annotations, relations, rebuildable index/embeddings) with explicit retention/backup and out-of-control disclosures. Writes nothing, mints no authority.",
        "migration-purge" => "owner migration-purge --control-pipe <pipe> --legacy-id <id> --confirm PURGE --reason <text>: erase the freshly previewed migrated original from both representations and the reverse map under the one durable purge ledger. Requires typed PURGE and the owner's reason; stale state, wrong confirmation or a missing map entry refuse with nothing purged.",
        "migration-purge-resume" => "owner migration-purge-resume --control-pipe <pipe> --legacy-id <id> --node-id <id> [--canonical-purge <id>] --confirm RESUME --reason <text>: resume an interrupted cross-representation purge from its durable reservations, idempotently; no purged identity is recreated. Omit --canonical-purge when the legacy side was already purged through its own owner surface.",
        "migration-export" => "owner migration-export --control-pipe <pipe> --legacy-id <id> --output-dir <path> --confirm EXPORT: export the exact retained original bytes and a provenance metadata sidecar that labels generated representations; the destination must not already exist and the vault is unchanged.",
        "upgrade" => "owner upgrade --control-pipe <pipe>: raise old content schemas while locked (secure passphrase prompt; keeps an encrypted rollback point; leaves the vault locked).",
        "upgrade-with-recovery-code" => "owner upgrade-with-recovery-code --control-pipe <pipe>: same upgrade with the recovery key.",
        "rollback" => "owner rollback --control-pipe <pipe> [--discard true]: restore (or discard) the encrypted rollback point while locked.",
        "rollback-with-recovery-code" => "owner rollback-with-recovery-code --control-pipe <pipe> [--discard true]: same rollback with the recovery key.",
        "migrate" => "owner migrate --config <legacy-settings.json>: one-time legacy plaintext cutover (service must be stopped; secure passphrase prompts; applies no access rule and takes no ownership). Not part of the daily path.",
        "help" => "owner help [--command <verb>] | owner <verb> --help: this help. Local text only; starts/connects/unlocks nothing.",
        "agent-search" => "owner agent-search --agent-pipe <pipe> --session-file <file> --query text [--offset N --limit N --kind K --current current|history --level L --as-of ISO --include-archived true]: scoped search inside the frozen session scope only (scope total, never vault counts).",
        "agent-brief" => "owner agent-brief --agent-pipe <pipe> --session-file <file> [--query text --budget-chars 200..8000 --context-project label --context-task label --include-archived true]: scoped brief projection under the caller's budget; never system instructions.",
        "agent-read" => "owner agent-read --agent-pipe <pipe> --session-file <file> --operation resource.read|source.read|workspace.file.read --resource-id <id> --resource-revision <rev>: scoped read at the exact approved revision (base64-framed on stdout).",
        "agent-context-pack" => "owner agent-context-pack --agent-pipe <pipe> --session-file <file> --budget-bytes <1..65536>: read only the owner-approved workspace.context.pack scope; returns complete verbatim entries with citations/relations, or explicit partial/unavailable gaps. Drift requires a new owner preview; no inference/provider call.",
        "workspace-folder-request" => "owner workspace-folder-request --agent-pipe <pipe> --folder-id <stable-folder-id> --purpose <text>: submit a fixed workspace.file.read request; returns only an opaque pending receipt and never creates access.",
        "workspace-request-status" => "owner workspace-request-status --agent-pipe <pipe> --request-id <id>: return only the pending/resolved status of a workspace folder request receipt.",
        "agent-workspace-recall" => "owner agent-workspace-recall --agent-pipe <pipe> --session-file <file> --operation workspace.cognitive.annotation.read|workspace.hybrid.search|workspace.relation.recall [--query text --offset N --limit N]: read only the exact selected operation subset; pins/currentness are rechecked and complete entries fit within the bounded response.",
        "agent-memory-read" => "owner agent-memory-read --agent-pipe <pipe> --session-file <file> --resource-id <id> --resource-revision <rev>: scoped item detail (memory.read grant only; a source-only grant denies here).",
        "agent-source-read" => "owner agent-source-read --agent-pipe <pipe> --session-file <file> --resource-id <id> --resource-revision <rev>: scoped source expansion (explicit source.read grant only).",
        "agent-source-snapshot-read" => "owner agent-source-snapshot-read --agent-pipe <pipe> --session-file <file> --snapshot-id <snap> --snapshot-revision <rev>: scoped snapshot expansion (explicit snapshot grant only).",
        "agent-collection-view" => "owner agent-collection-view --agent-pipe <pipe> --session-file <file>: permission-filtered collection view of the frozen scope (approved IDs/revisions only).",
        "agent-feedback" => "owner agent-feedback --agent-pipe <pipe> --session-file <file> --input-file <draft.json>: agent verdict inside the grant (ID minted server-side).",
        "agent-feedback-read" => "owner agent-feedback-read --agent-pipe <pipe> --session-file <file> --resource-id <fb> --resource-revision <rev>: scoped feedback read.",
        "agent-propose" => "owner agent-propose --agent-pipe <pipe> --session-file <file> --input-file <proposal-draft.json>: create a pending proposal inside the grant (propose only; never publishes).",
        "agent-relation-resolve" => "owner agent-relation-resolve --agent-pipe <pipe> --session-file <file> --input-file <resolve.json>: resolve titles/IDs inside the granted revisions; ambiguous endpoints ask instead of mutating.",
        "agent-relation-list" => "owner agent-relation-list --agent-pipe <pipe> --session-file <file>: scoped relation projection of the frozen scope.",
        "agent-relation-create" => "owner agent-relation-create --agent-pipe <pipe> --session-file <file> --input-file <draft.json>: agent link (always proposed; acceptance is an owner act).",
        "agent-relation-supersede" => "owner agent-relation-supersede --agent-pipe <pipe> --session-file <file> --input-file <draft.json>: agent supersedes link (always proposed).",
        "agent-relation-unlink" => "owner agent-relation-unlink --agent-pipe <pipe> --session-file <file> --resource-id <rel> --resource-revision <rev> --input-file <transition.json>: agent unlink (explicit reversible act; never owner confirmation).",
        "agent-relation-restore" => "owner agent-relation-restore --agent-pipe <pipe> --session-file <file> --resource-id <rel> --resource-revision <rev> --input-file <transition.json>: agent undo back to proposed.",
        "request" => "owner request --agent-pipe <pipe> --catalog-ids <cid,...> --purpose text --operations ... [--agent-id A --agent-context C --provider P --model M --disclosure-context D]: file an agent access request (IDs/purpose only; authorization stays owner-side).",
        "request-status" => "owner request-status --agent-pipe <pipe> --request-id <rid>: status of one access request.",
        "catalog-query" => "owner catalog-query --agent-pipe <pipe> --query text: public catalog discovery (IDs/labels/descriptions the owner published; never bodies).",
        "agent-catalog-list" => "owner agent-catalog-list --agent-pipe <pipe>: list the published agent catalog.",
        "authorize" => "owner authorize --agent-pipe <pipe> --session-file <file> --operation <op> [--resource-id <id> --resource-revision N --destination-resource-id <id> --destination-revision N --provider P --model M --estimated-cost-usd N --input-tokens N --output-tokens N]: allow/deny decision for one scoped operation (no content).",
        _ => null,
    };



    private sealed class CommandOptions
    {
        private readonly Dictionary<string, string> _values;

        private CommandOptions(Dictionary<string, string> values) => _values = values;

        public string Required(string name) => _values.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new ArgumentException("A required option is missing.");

        public string? Optional(string name) => _values.TryGetValue(name, out var value) ? value : null;

        public void RequireOnly(params string[] allowed)
        {
            if (_values.Keys.Any(key => !allowed.Contains(key, StringComparer.Ordinal)))
            {
                throw new ArgumentException("An option is not valid for this command.");
            }
        }

        public static CommandOptions Parse(string[] args)
        {
            if (args.Length % 2 != 0)
            {
                throw new ArgumentException("Invalid command options.");
            }

            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var index = 0; index < args.Length; index += 2)
            {
                if (!args[index].StartsWith("--", StringComparison.Ordinal) || !values.TryAdd(args[index], args[index + 1]))
                {
                    throw new ArgumentException("Invalid command options.");
                }
            }

            return new CommandOptions(values);
        }
    }
}
