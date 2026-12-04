using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MoleculeBridge.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuditEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    OccurredAt = table.Column<string>(type: "TEXT", nullable: false),
                    Actor = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Action = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    EntityType = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    EntityId = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: true),
                    DetailsJson = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditEvents", x => x.Id);
                    table.CheckConstraint("CK_AuditEvents_Action", "length(trim(\"Action\")) > 0");
                    table.CheckConstraint("CK_AuditEvents_Actor", "length(trim(\"Actor\")) > 0");
                });

            migrationBuilder.CreateTable(
                name: "Compounds",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    DisplayLabel = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    OriginalStructure = table.Column<string>(type: "TEXT", nullable: true),
                    StructureFormat = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    InChIKey = table.Column<string>(type: "TEXT", maxLength: 27, nullable: true),
                    DataClassification = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Compounds", x => x.Id);
                    table.CheckConstraint("CK_Compounds_DataClassification", "\"DataClassification\" IN ('PublicHistorical', 'Synthetic')");
                });

            migrationBuilder.CreateTable(
                name: "ModelProviders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true),
                    DataClassification = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelProviders", x => x.Id);
                    table.CheckConstraint("CK_ModelProviders_DataClassification", "\"DataClassification\" IN ('PublicHistorical', 'Synthetic')");
                });

            migrationBuilder.CreateTable(
                name: "ScientificTargets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Key = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    Symbol = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: true),
                    ProteinAccession = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    AccessionNamespace = table.Column<string>(type: "TEXT", nullable: true),
                    Organism = table.Column<string>(type: "TEXT", nullable: true),
                    ConstructDescription = table.Column<string>(type: "TEXT", nullable: true),
                    ConstructReference = table.Column<string>(type: "TEXT", nullable: true),
                    DataClassification = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScientificTargets", x => x.Id);
                    table.CheckConstraint("CK_ScientificTargets_DataClassification", "\"DataClassification\" IN ('PublicHistorical', 'Synthetic')");
                });

            migrationBuilder.CreateTable(
                name: "SourceDatasets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Key = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    DataClassification = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Publisher = table.Column<string>(type: "TEXT", nullable: true),
                    PublishedIdentifier = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    SourceUri = table.Column<string>(type: "TEXT", nullable: true),
                    SourceVersion = table.Column<string>(type: "TEXT", nullable: true),
                    License = table.Column<string>(type: "TEXT", nullable: true),
                    LicenseUri = table.Column<string>(type: "TEXT", nullable: true),
                    Attribution = table.Column<string>(type: "TEXT", nullable: true),
                    KnownLimitations = table.Column<string>(type: "TEXT", nullable: true),
                    RetrievedAt = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SourceDatasets", x => x.Id);
                    table.CheckConstraint("CK_SourceDatasets_DataClassification", "\"DataClassification\" IN ('PublicHistorical', 'Synthetic')");
                    table.CheckConstraint("CK_SourceDatasets_Key", "length(trim(\"Key\")) > 0");
                });

            migrationBuilder.CreateTable(
                name: "ModelVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ModelProviderId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ModelName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Version = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    ScoreType = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    ScoreDirection = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Endpoint = table.Column<string>(type: "TEXT", nullable: true),
                    ScoreUnit = table.Column<string>(type: "TEXT", nullable: true),
                    ReleasedAt = table.Column<string>(type: "TEXT", nullable: true),
                    DataClassification = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ModelVersions", x => x.Id);
                    table.CheckConstraint("CK_ModelVersions_DataClassification", "\"DataClassification\" IN ('PublicHistorical', 'Synthetic')");
                    table.CheckConstraint("CK_ModelVersions_ScoreDirection", "\"ScoreDirection\" IN ('Unknown', 'HigherIsBetter', 'LowerIsBetter')");
                    table.CheckConstraint("CK_ModelVersions_ScoreType", "\"ScoreType\" IN ('Unknown', 'PActivity', 'Kd', 'Ki', 'IC50', 'PercentBinding', 'Probability', 'Rank', 'Binary', 'Other')");
                    table.ForeignKey(
                        name: "FK_ModelVersions_ModelProviders_ModelProviderId",
                        column: x => x.ModelProviderId,
                        principalTable: "ModelProviders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AssayDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Key = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false),
                    Method = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Endpoint = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    ProtocolVersion = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    ScientificTargetId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DefaultUnit = table.Column<string>(type: "TEXT", nullable: true),
                    Description = table.Column<string>(type: "TEXT", nullable: true),
                    DataClassification = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AssayDefinitions", x => x.Id);
                    table.CheckConstraint("CK_AssayDefinitions_DataClassification", "\"DataClassification\" IN ('PublicHistorical', 'Synthetic')");
                    table.CheckConstraint("CK_AssayDefinitions_Endpoint", "length(trim(\"Endpoint\")) > 0");
                    table.CheckConstraint("CK_AssayDefinitions_Method", "length(trim(\"Method\")) > 0");
                    table.ForeignKey(
                        name: "FK_AssayDefinitions_ScientificTargets_ScientificTargetId",
                        column: x => x.ScientificTargetId,
                        principalTable: "ScientificTargets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ResearchPrograms",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Key = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    Description = table.Column<string>(type: "TEXT", nullable: true),
                    DataClassification = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    PrimaryTargetId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResearchPrograms", x => x.Id);
                    table.CheckConstraint("CK_ResearchPrograms_DataClassification", "\"DataClassification\" IN ('PublicHistorical', 'Synthetic')");
                    table.CheckConstraint("CK_ResearchPrograms_Key", "length(trim(\"Key\")) > 0");
                    table.CheckConstraint("CK_ResearchPrograms_Status", "\"Status\" IN ('Draft', 'Active', 'Archived')");
                    table.ForeignKey(
                        name: "FK_ResearchPrograms_ScientificTargets_PrimaryTargetId",
                        column: x => x.PrimaryTargetId,
                        principalTable: "ScientificTargets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DiscoveryCycles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ResearchProgramId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SourceRoundKey = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    SequenceNumber = table.Column<int>(type: "INTEGER", nullable: true),
                    StartedAt = table.Column<string>(type: "TEXT", nullable: true),
                    EndedAt = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiscoveryCycles", x => x.Id);
                    table.CheckConstraint("CK_DiscoveryCycles_SequenceNumber", "\"SequenceNumber\" IS NULL OR \"SequenceNumber\" >= 1");
                    table.CheckConstraint("CK_DiscoveryCycles_SourceRoundKey", "length(trim(\"SourceRoundKey\")) > 0");
                    table.ForeignKey(
                        name: "FK_DiscoveryCycles_ResearchPrograms_ResearchProgramId",
                        column: x => x.ResearchProgramId,
                        principalTable: "ResearchPrograms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EvaluationPlans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ResearchProgramId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PlanKey = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    Version = table.Column<int>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Endpoint = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    AssayContext = table.Column<string>(type: "TEXT", nullable: true),
                    CohortDefinition = table.Column<string>(type: "TEXT", nullable: true),
                    OutcomeDefinition = table.Column<string>(type: "TEXT", nullable: true),
                    Threshold = table.Column<double>(type: "REAL", nullable: true),
                    ThresholdUnit = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    ThresholdQualifier = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    ReplicatePolicy = table.Column<string>(type: "TEXT", nullable: true),
                    BaselineRule = table.Column<string>(type: "TEXT", nullable: true),
                    PlanJson = table.Column<string>(type: "TEXT", nullable: true),
                    ChangeReason = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<string>(type: "TEXT", nullable: false),
                    FrozenAt = table.Column<string>(type: "TEXT", nullable: true),
                    SupersedesPlanId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvaluationPlans", x => x.Id);
                    table.CheckConstraint("CK_EvaluationPlans_FrozenAt", "(\"Status\" = 'Frozen') = (\"FrozenAt\" IS NOT NULL)");
                    table.CheckConstraint("CK_EvaluationPlans_Status", "\"Status\" IN ('Draft', 'Frozen')");
                    table.CheckConstraint("CK_EvaluationPlans_Supersession", "(\"SupersedesPlanId\" IS NULL AND \"Version\" = 1) OR (\"SupersedesPlanId\" IS NOT NULL AND \"Version\" > 1 AND \"ChangeReason\" IS NOT NULL AND length(trim(\"ChangeReason\")) > 0)");
                    table.CheckConstraint("CK_EvaluationPlans_ThresholdQualifier", "\"ThresholdQualifier\" IS NULL OR \"ThresholdQualifier\" IN ('EqualTo', 'LessThan', 'LessThanOrEqualTo', 'GreaterThan', 'GreaterThanOrEqualTo', 'Approximately')");
                    table.CheckConstraint("CK_EvaluationPlans_Version", "\"Version\" >= 1");
                    table.ForeignKey(
                        name: "FK_EvaluationPlans_EvaluationPlans_SupersedesPlanId",
                        column: x => x.SupersedesPlanId,
                        principalTable: "EvaluationPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EvaluationPlans_ResearchPrograms_ResearchProgramId",
                        column: x => x.ResearchProgramId,
                        principalTable: "ResearchPrograms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ImportBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    SourceDatasetId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ResearchProgramId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DiscoveryCycleId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Kind = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    SourceFileName = table.Column<string>(type: "TEXT", maxLength: 400, nullable: false),
                    SourceFileSha256 = table.Column<string>(type: "TEXT", fixedLength: true, maxLength: 64, nullable: false),
                    SourceFileSizeBytes = table.Column<long>(type: "INTEGER", nullable: true),
                    MappingVersion = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    SourceRowCount = table.Column<int>(type: "INTEGER", nullable: true),
                    AcceptedRowCount = table.Column<int>(type: "INTEGER", nullable: true),
                    RejectedRowCount = table.Column<int>(type: "INTEGER", nullable: true),
                    StartedAt = table.Column<string>(type: "TEXT", nullable: false),
                    CompletedAt = table.Column<string>(type: "TEXT", nullable: true),
                    ImportedBy = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImportBatches", x => x.Id);
                    table.CheckConstraint("CK_ImportBatches_Counts", "(\"SourceRowCount\" IS NULL OR \"SourceRowCount\" >= 0) AND (\"AcceptedRowCount\" IS NULL OR \"AcceptedRowCount\" >= 0) AND (\"RejectedRowCount\" IS NULL OR \"RejectedRowCount\" >= 0)");
                    table.CheckConstraint("CK_ImportBatches_FileSize", "\"SourceFileSizeBytes\" IS NULL OR \"SourceFileSizeBytes\" >= 0");
                    table.CheckConstraint("CK_ImportBatches_Kind", "\"Kind\" IN ('ExperimentalResults', 'Predictions', 'Nominations', 'ReferenceRanking')");
                    table.CheckConstraint("CK_ImportBatches_MappingVersion", "length(trim(\"MappingVersion\")) > 0");
                    table.CheckConstraint("CK_ImportBatches_SourceFileSha256", "length(\"SourceFileSha256\") = 64 AND \"SourceFileSha256\" NOT GLOB '*[^0-9a-f]*'");
                    table.CheckConstraint("CK_ImportBatches_Status", "\"Status\" IN ('Staged', 'Committed', 'Failed', 'RolledBack')");
                    table.ForeignKey(
                        name: "FK_ImportBatches_DiscoveryCycles_DiscoveryCycleId",
                        column: x => x.DiscoveryCycleId,
                        principalTable: "DiscoveryCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ImportBatches_ResearchPrograms_ResearchProgramId",
                        column: x => x.ResearchProgramId,
                        principalTable: "ResearchPrograms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ImportBatches_SourceDatasets_SourceDatasetId",
                        column: x => x.SourceDatasetId,
                        principalTable: "SourceDatasets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EvaluationRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    EvaluationPlanId = table.Column<Guid>(type: "TEXT", nullable: false),
                    EngineVersion = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    RuleSetVersion = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    InputHash = table.Column<string>(type: "TEXT", fixedLength: true, maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    MetricsJson = table.Column<string>(type: "TEXT", nullable: true),
                    Notes = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<string>(type: "TEXT", nullable: false),
                    DataClassification = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvaluationRuns", x => x.Id);
                    table.CheckConstraint("CK_EvaluationRuns_DataClassification", "\"DataClassification\" IN ('PublicHistorical', 'Synthetic')");
                    table.CheckConstraint("CK_EvaluationRuns_InputHash", "length(\"InputHash\") = 64 AND \"InputHash\" NOT GLOB '*[^0-9a-f]*'");
                    table.CheckConstraint("CK_EvaluationRuns_Status", "\"Status\" IN ('Created', 'Completed', 'Failed')");
                    table.ForeignKey(
                        name: "FK_EvaluationRuns_EvaluationPlans_EvaluationPlanId",
                        column: x => x.EvaluationPlanId,
                        principalTable: "EvaluationPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PredictionBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ResearchProgramId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DiscoveryCycleId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ModelVersionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ImportBatchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Label = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    SubmittedAt = table.Column<string>(type: "TEXT", nullable: true),
                    RecordedAt = table.Column<string>(type: "TEXT", nullable: false),
                    DataClassification = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PredictionBatches", x => x.Id);
                    table.CheckConstraint("CK_PredictionBatches_DataClassification", "\"DataClassification\" IN ('PublicHistorical', 'Synthetic')");
                    table.ForeignKey(
                        name: "FK_PredictionBatches_DiscoveryCycles_DiscoveryCycleId",
                        column: x => x.DiscoveryCycleId,
                        principalTable: "DiscoveryCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PredictionBatches_ImportBatches_ImportBatchId",
                        column: x => x.ImportBatchId,
                        principalTable: "ImportBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PredictionBatches_ModelVersions_ModelVersionId",
                        column: x => x.ModelVersionId,
                        principalTable: "ModelVersions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PredictionBatches_ResearchPrograms_ResearchProgramId",
                        column: x => x.ResearchProgramId,
                        principalTable: "ResearchPrograms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RawSourceRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ImportBatchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SheetName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    RowNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    ColumnRange = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    RawContentJson = table.Column<string>(type: "TEXT", nullable: false),
                    RawContentSha256 = table.Column<string>(type: "TEXT", fixedLength: true, maxLength: 64, nullable: false),
                    ParseStatus = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    ParseMessage = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RawSourceRecords", x => x.Id);
                    table.CheckConstraint("CK_RawSourceRecords_ParseStatus", "\"ParseStatus\" IN ('Parsed', 'ParsedWithWarnings', 'Failed', 'Blank')");
                    table.CheckConstraint("CK_RawSourceRecords_RawContentSha256", "length(\"RawContentSha256\") = 64 AND \"RawContentSha256\" NOT GLOB '*[^0-9a-f]*'");
                    table.CheckConstraint("CK_RawSourceRecords_RowNumber", "\"RowNumber\" >= 1");
                    table.ForeignKey(
                        name: "FK_RawSourceRecords_ImportBatches_ImportBatchId",
                        column: x => x.ImportBatchId,
                        principalTable: "ImportBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompoundIdentifiers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CompoundId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Namespace = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    ExternalId = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    MappingStatus = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    SourceDatasetId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RawSourceRecordId = table.Column<Guid>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompoundIdentifiers", x => x.Id);
                    table.CheckConstraint("CK_CompoundIdentifiers_ExternalId", "length(trim(\"ExternalId\")) > 0");
                    table.CheckConstraint("CK_CompoundIdentifiers_MappingStatus", "\"MappingStatus\" IN ('SourceAsserted', 'Reviewed', 'Conflict')");
                    table.CheckConstraint("CK_CompoundIdentifiers_Namespace", "length(trim(\"Namespace\")) > 0");
                    table.ForeignKey(
                        name: "FK_CompoundIdentifiers_Compounds_CompoundId",
                        column: x => x.CompoundId,
                        principalTable: "Compounds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundIdentifiers_RawSourceRecords_RawSourceRecordId",
                        column: x => x.RawSourceRecordId,
                        principalTable: "RawSourceRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundIdentifiers_SourceDatasets_SourceDatasetId",
                        column: x => x.SourceDatasetId,
                        principalTable: "SourceDatasets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CompoundNominations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ResearchProgramId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DiscoveryCycleId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CompoundId = table.Column<Guid>(type: "TEXT", nullable: false),
                    NominatedBy = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    SourceNominationId = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Status = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    NominatedAt = table.Column<string>(type: "TEXT", nullable: true),
                    RecordedAt = table.Column<string>(type: "TEXT", nullable: false),
                    RawSourceRecordId = table.Column<Guid>(type: "TEXT", nullable: true),
                    DataClassification = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CompoundNominations", x => x.Id);
                    table.CheckConstraint("CK_CompoundNominations_DataClassification", "\"DataClassification\" IN ('PublicHistorical', 'Synthetic')");
                    table.CheckConstraint("CK_CompoundNominations_Status", "\"Status\" IN ('Nominated', 'Withdrawn')");
                    table.ForeignKey(
                        name: "FK_CompoundNominations_Compounds_CompoundId",
                        column: x => x.CompoundId,
                        principalTable: "Compounds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundNominations_DiscoveryCycles_DiscoveryCycleId",
                        column: x => x.DiscoveryCycleId,
                        principalTable: "DiscoveryCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundNominations_RawSourceRecords_RawSourceRecordId",
                        column: x => x.RawSourceRecordId,
                        principalTable: "RawSourceRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CompoundNominations_ResearchPrograms_ResearchProgramId",
                        column: x => x.ResearchProgramId,
                        principalTable: "ResearchPrograms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ExperimentalResults",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ResearchProgramId = table.Column<Guid>(type: "TEXT", nullable: false),
                    DiscoveryCycleId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CompoundId = table.Column<Guid>(type: "TEXT", nullable: false),
                    AssayDefinitionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ScientificTargetId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ImportBatchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RawSourceRecordId = table.Column<Guid>(type: "TEXT", nullable: true),
                    SourceColumnReference = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    SampleReference = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    ReplicateReference = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    ReplicateNumber = table.Column<int>(type: "INTEGER", nullable: true),
                    OriginalValueText = table.Column<string>(type: "TEXT", nullable: true),
                    OriginalValue = table.Column<double>(type: "REAL", nullable: true),
                    OriginalUnit = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    Qualifier = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    NormalizedValue = table.Column<double>(type: "REAL", nullable: true),
                    NormalizedUnit = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    NormalizationMethod = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    OutcomeStatus = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    MeasuredAt = table.Column<string>(type: "TEXT", nullable: true),
                    AvailableAt = table.Column<string>(type: "TEXT", nullable: true),
                    RecordedAt = table.Column<string>(type: "TEXT", nullable: false),
                    Notes = table.Column<string>(type: "TEXT", nullable: true),
                    SupersedesResultId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RevisionNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    RevisionReason = table.Column<string>(type: "TEXT", nullable: true),
                    DataClassification = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExperimentalResults", x => x.Id);
                    table.CheckConstraint("CK_ExperimentalResults_DataClassification", "\"DataClassification\" IN ('PublicHistorical', 'Synthetic')");
                    table.CheckConstraint("CK_ExperimentalResults_NormalizedValue", "\"NormalizedValue\" IS NULL OR (\"NormalizedUnit\" IS NOT NULL AND (\"NormalizedUnit\" <> 'M' OR \"NormalizedValue\" > 0))");
                    table.CheckConstraint("CK_ExperimentalResults_NoValueWithoutObservation", "\"OutcomeStatus\" NOT IN ('Pending', 'Unavailable') OR (\"OriginalValue\" IS NULL AND \"NormalizedValue\" IS NULL)");
                    table.CheckConstraint("CK_ExperimentalResults_OutcomeStatus", "\"OutcomeStatus\" IN ('Measured', 'Pending', 'Failed', 'Inconclusive', 'Unavailable')");
                    table.CheckConstraint("CK_ExperimentalResults_Qualifier", "\"Qualifier\" IS NULL OR \"Qualifier\" IN ('EqualTo', 'LessThan', 'LessThanOrEqualTo', 'GreaterThan', 'GreaterThanOrEqualTo', 'Approximately')");
                    table.CheckConstraint("CK_ExperimentalResults_ReplicateNumber", "\"ReplicateNumber\" IS NULL OR \"ReplicateNumber\" >= 1");
                    table.CheckConstraint("CK_ExperimentalResults_Revision", "(\"SupersedesResultId\" IS NULL AND \"RevisionNumber\" = 1) OR (\"SupersedesResultId\" IS NOT NULL AND \"RevisionNumber\" > 1 AND \"RevisionReason\" IS NOT NULL AND length(trim(\"RevisionReason\")) > 0)");
                    table.ForeignKey(
                        name: "FK_ExperimentalResults_AssayDefinitions_AssayDefinitionId",
                        column: x => x.AssayDefinitionId,
                        principalTable: "AssayDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExperimentalResults_Compounds_CompoundId",
                        column: x => x.CompoundId,
                        principalTable: "Compounds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExperimentalResults_DiscoveryCycles_DiscoveryCycleId",
                        column: x => x.DiscoveryCycleId,
                        principalTable: "DiscoveryCycles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExperimentalResults_ExperimentalResults_SupersedesResultId",
                        column: x => x.SupersedesResultId,
                        principalTable: "ExperimentalResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExperimentalResults_ImportBatches_ImportBatchId",
                        column: x => x.ImportBatchId,
                        principalTable: "ImportBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExperimentalResults_RawSourceRecords_RawSourceRecordId",
                        column: x => x.RawSourceRecordId,
                        principalTable: "RawSourceRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExperimentalResults_ResearchPrograms_ResearchProgramId",
                        column: x => x.ResearchProgramId,
                        principalTable: "ResearchPrograms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ExperimentalResults_ScientificTargets_ScientificTargetId",
                        column: x => x.ScientificTargetId,
                        principalTable: "ScientificTargets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PredictionRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    PredictionBatchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CompoundId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CompoundNominationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ScientificTargetId = table.Column<Guid>(type: "TEXT", nullable: true),
                    AssayContext = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Endpoint = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                    ScoreType = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    OriginalValueText = table.Column<string>(type: "TEXT", nullable: true),
                    PredictedValue = table.Column<double>(type: "REAL", nullable: true),
                    Unit = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    Qualifier = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    PredictedAt = table.Column<string>(type: "TEXT", nullable: true),
                    RecordedAt = table.Column<string>(type: "TEXT", nullable: false),
                    RawSourceRecordId = table.Column<Guid>(type: "TEXT", nullable: true),
                    SourceColumnReference = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    SupersedesPredictionId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RevisionNumber = table.Column<int>(type: "INTEGER", nullable: false),
                    RevisionReason = table.Column<string>(type: "TEXT", nullable: true),
                    DataClassification = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PredictionRecords", x => x.Id);
                    table.CheckConstraint("CK_PredictionRecords_DataClassification", "\"DataClassification\" IN ('PublicHistorical', 'Synthetic')");
                    table.CheckConstraint("CK_PredictionRecords_Qualifier", "\"Qualifier\" IS NULL OR \"Qualifier\" IN ('EqualTo', 'LessThan', 'LessThanOrEqualTo', 'GreaterThan', 'GreaterThanOrEqualTo', 'Approximately')");
                    table.CheckConstraint("CK_PredictionRecords_Revision", "(\"SupersedesPredictionId\" IS NULL AND \"RevisionNumber\" = 1) OR (\"SupersedesPredictionId\" IS NOT NULL AND \"RevisionNumber\" > 1 AND \"RevisionReason\" IS NOT NULL AND length(trim(\"RevisionReason\")) > 0)");
                    table.CheckConstraint("CK_PredictionRecords_ScoreType", "\"ScoreType\" IN ('Unknown', 'PActivity', 'Kd', 'Ki', 'IC50', 'PercentBinding', 'Probability', 'Rank', 'Binary', 'Other')");
                    table.ForeignKey(
                        name: "FK_PredictionRecords_CompoundNominations_CompoundNominationId",
                        column: x => x.CompoundNominationId,
                        principalTable: "CompoundNominations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PredictionRecords_Compounds_CompoundId",
                        column: x => x.CompoundId,
                        principalTable: "Compounds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PredictionRecords_PredictionBatches_PredictionBatchId",
                        column: x => x.PredictionBatchId,
                        principalTable: "PredictionBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PredictionRecords_PredictionRecords_SupersedesPredictionId",
                        column: x => x.SupersedesPredictionId,
                        principalTable: "PredictionRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PredictionRecords_RawSourceRecords_RawSourceRecordId",
                        column: x => x.RawSourceRecordId,
                        principalTable: "RawSourceRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PredictionRecords_ScientificTargets_ScientificTargetId",
                        column: x => x.ScientificTargetId,
                        principalTable: "ScientificTargets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReconciliationResults",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    EvaluationPlanId = table.Column<Guid>(type: "TEXT", nullable: false),
                    RuleSetVersion = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    CompoundNominationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    PredictionRecordId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ExperimentalResultId = table.Column<Guid>(type: "TEXT", nullable: true),
                    MatchState = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Eligibility = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    ReasonCode = table.Column<string>(type: "TEXT", maxLength: 50, nullable: true),
                    Reason = table.Column<string>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<string>(type: "TEXT", nullable: false),
                    DataClassification = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReconciliationResults", x => x.Id);
                    table.CheckConstraint("CK_ReconciliationResults_DataClassification", "\"DataClassification\" IN ('PublicHistorical', 'Synthetic')");
                    table.CheckConstraint("CK_ReconciliationResults_Eligibility", "\"Eligibility\" IN ('Eligible', 'Ineligible', 'Unknown')");
                    table.CheckConstraint("CK_ReconciliationResults_MatchState", "\"MatchState\" IN ('Matched', 'Unmatched', 'Ambiguous', 'Incompatible')");
                    table.CheckConstraint("CK_ReconciliationResults_Subject", "\"CompoundNominationId\" IS NOT NULL OR \"PredictionRecordId\" IS NOT NULL OR \"ExperimentalResultId\" IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_ReconciliationResults_CompoundNominations_CompoundNominationId",
                        column: x => x.CompoundNominationId,
                        principalTable: "CompoundNominations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReconciliationResults_EvaluationPlans_EvaluationPlanId",
                        column: x => x.EvaluationPlanId,
                        principalTable: "EvaluationPlans",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReconciliationResults_ExperimentalResults_ExperimentalResultId",
                        column: x => x.ExperimentalResultId,
                        principalTable: "ExperimentalResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReconciliationResults_PredictionRecords_PredictionRecordId",
                        column: x => x.PredictionRecordId,
                        principalTable: "PredictionRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EvaluationRunInputs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    EvaluationRunId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Role = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    CompoundNominationId = table.Column<Guid>(type: "TEXT", nullable: true),
                    PredictionRecordId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ExperimentalResultId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ReconciliationResultId = table.Column<Guid>(type: "TEXT", nullable: true),
                    Included = table.Column<bool>(type: "INTEGER", nullable: false),
                    ExclusionReason = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EvaluationRunInputs", x => x.Id);
                    table.CheckConstraint("CK_EvaluationRunInputs_ExactlyOneReference", "(\"Role\" = 'Nomination' AND \"CompoundNominationId\" IS NOT NULL AND \"PredictionRecordId\" IS NULL AND \"ExperimentalResultId\" IS NULL AND \"ReconciliationResultId\" IS NULL) OR (\"Role\" = 'Prediction' AND \"PredictionRecordId\" IS NOT NULL AND \"CompoundNominationId\" IS NULL AND \"ExperimentalResultId\" IS NULL AND \"ReconciliationResultId\" IS NULL) OR (\"Role\" = 'ExperimentalResult' AND \"ExperimentalResultId\" IS NOT NULL AND \"CompoundNominationId\" IS NULL AND \"PredictionRecordId\" IS NULL AND \"ReconciliationResultId\" IS NULL) OR (\"Role\" = 'ReconciliationResult' AND \"ReconciliationResultId\" IS NOT NULL AND \"CompoundNominationId\" IS NULL AND \"PredictionRecordId\" IS NULL AND \"ExperimentalResultId\" IS NULL)");
                    table.CheckConstraint("CK_EvaluationRunInputs_ExclusionReason", "\"Included\" = 1 OR (\"ExclusionReason\" IS NOT NULL AND length(trim(\"ExclusionReason\")) > 0)");
                    table.CheckConstraint("CK_EvaluationRunInputs_Role", "\"Role\" IN ('Nomination', 'Prediction', 'ExperimentalResult', 'ReconciliationResult')");
                    table.ForeignKey(
                        name: "FK_EvaluationRunInputs_CompoundNominations_CompoundNominationId",
                        column: x => x.CompoundNominationId,
                        principalTable: "CompoundNominations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EvaluationRunInputs_EvaluationRuns_EvaluationRunId",
                        column: x => x.EvaluationRunId,
                        principalTable: "EvaluationRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EvaluationRunInputs_ExperimentalResults_ExperimentalResultId",
                        column: x => x.ExperimentalResultId,
                        principalTable: "ExperimentalResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EvaluationRunInputs_PredictionRecords_PredictionRecordId",
                        column: x => x.PredictionRecordId,
                        principalTable: "PredictionRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EvaluationRunInputs_ReconciliationResults_ReconciliationResultId",
                        column: x => x.ReconciliationResultId,
                        principalTable: "ReconciliationResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ValidationFindings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    RuleCode = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    RuleVersion = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    Severity = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Message = table.Column<string>(type: "TEXT", nullable: false),
                    ExpectedValue = table.Column<string>(type: "TEXT", nullable: true),
                    ActualValue = table.Column<string>(type: "TEXT", nullable: true),
                    ImportBatchId = table.Column<Guid>(type: "TEXT", nullable: true),
                    RawSourceRecordId = table.Column<Guid>(type: "TEXT", nullable: true),
                    PredictionRecordId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ExperimentalResultId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ReconciliationResultId = table.Column<Guid>(type: "TEXT", nullable: true),
                    CreatedAt = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ValidationFindings", x => x.Id);
                    table.CheckConstraint("CK_ValidationFindings_AffectedRecord", "\"ImportBatchId\" IS NOT NULL OR \"RawSourceRecordId\" IS NOT NULL OR \"PredictionRecordId\" IS NOT NULL OR \"ExperimentalResultId\" IS NOT NULL OR \"ReconciliationResultId\" IS NOT NULL");
                    table.CheckConstraint("CK_ValidationFindings_RuleCode", "length(trim(\"RuleCode\")) > 0");
                    table.CheckConstraint("CK_ValidationFindings_Severity", "\"Severity\" IN ('Information', 'Warning', 'Error', 'Blocking')");
                    table.CheckConstraint("CK_ValidationFindings_Status", "\"Status\" IN ('Open', 'Resolved', 'AcceptedWithLimitation', 'Dismissed')");
                    table.ForeignKey(
                        name: "FK_ValidationFindings_ExperimentalResults_ExperimentalResultId",
                        column: x => x.ExperimentalResultId,
                        principalTable: "ExperimentalResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ValidationFindings_ImportBatches_ImportBatchId",
                        column: x => x.ImportBatchId,
                        principalTable: "ImportBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ValidationFindings_PredictionRecords_PredictionRecordId",
                        column: x => x.PredictionRecordId,
                        principalTable: "PredictionRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ValidationFindings_RawSourceRecords_RawSourceRecordId",
                        column: x => x.RawSourceRecordId,
                        principalTable: "RawSourceRecords",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ValidationFindings_ReconciliationResults_ReconciliationResultId",
                        column: x => x.ReconciliationResultId,
                        principalTable: "ReconciliationResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReviewDecisions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ValidationFindingId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ReconciliationResultId = table.Column<Guid>(type: "TEXT", nullable: true),
                    ReviewerName = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    ReviewerRole = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    Decision = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Reason = table.Column<string>(type: "TEXT", nullable: false),
                    EvidenceReference = table.Column<string>(type: "TEXT", nullable: true),
                    DecidedAt = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReviewDecisions", x => x.Id);
                    table.CheckConstraint("CK_ReviewDecisions_Decision", "\"Decision\" IN ('Accept', 'Reject', 'AcceptWithLimitation', 'RequestMoreInformation')");
                    table.CheckConstraint("CK_ReviewDecisions_Reason", "length(trim(\"Reason\")) > 0");
                    table.CheckConstraint("CK_ReviewDecisions_ReviewerName", "length(trim(\"ReviewerName\")) > 0");
                    table.CheckConstraint("CK_ReviewDecisions_Subject", "\"ValidationFindingId\" IS NOT NULL OR \"ReconciliationResultId\" IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_ReviewDecisions_ReconciliationResults_ReconciliationResultId",
                        column: x => x.ReconciliationResultId,
                        principalTable: "ReconciliationResults",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReviewDecisions_ValidationFindings_ValidationFindingId",
                        column: x => x.ValidationFindingId,
                        principalTable: "ValidationFindings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AssayDefinitions_Key",
                table: "AssayDefinitions",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AssayDefinitions_Method_Endpoint",
                table: "AssayDefinitions",
                columns: new[] { "Method", "Endpoint" });

            migrationBuilder.CreateIndex(
                name: "IX_AssayDefinitions_ScientificTargetId",
                table: "AssayDefinitions",
                column: "ScientificTargetId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvents_EntityType_EntityId",
                table: "AuditEvents",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEvents_OccurredAt",
                table: "AuditEvents",
                column: "OccurredAt");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundIdentifiers_CompoundId",
                table: "CompoundIdentifiers",
                column: "CompoundId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundIdentifiers_Namespace_ExternalId",
                table: "CompoundIdentifiers",
                columns: new[] { "Namespace", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CompoundIdentifiers_RawSourceRecordId",
                table: "CompoundIdentifiers",
                column: "RawSourceRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundIdentifiers_SourceDatasetId",
                table: "CompoundIdentifiers",
                column: "SourceDatasetId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundNominations_CompoundId",
                table: "CompoundNominations",
                column: "CompoundId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundNominations_DiscoveryCycleId_SourceNominationId",
                table: "CompoundNominations",
                columns: new[] { "DiscoveryCycleId", "SourceNominationId" },
                unique: true,
                filter: "\"SourceNominationId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundNominations_RawSourceRecordId",
                table: "CompoundNominations",
                column: "RawSourceRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_CompoundNominations_ResearchProgramId_DiscoveryCycleId",
                table: "CompoundNominations",
                columns: new[] { "ResearchProgramId", "DiscoveryCycleId" });

            migrationBuilder.CreateIndex(
                name: "IX_Compounds_DataClassification",
                table: "Compounds",
                column: "DataClassification");

            migrationBuilder.CreateIndex(
                name: "IX_Compounds_InChIKey",
                table: "Compounds",
                column: "InChIKey");

            migrationBuilder.CreateIndex(
                name: "IX_DiscoveryCycles_ResearchProgramId_SourceRoundKey",
                table: "DiscoveryCycles",
                columns: new[] { "ResearchProgramId", "SourceRoundKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationPlans_ResearchProgramId_PlanKey_Version",
                table: "EvaluationPlans",
                columns: new[] { "ResearchProgramId", "PlanKey", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationPlans_SupersedesPlanId",
                table: "EvaluationPlans",
                column: "SupersedesPlanId",
                unique: true,
                filter: "\"SupersedesPlanId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationRunInputs_CompoundNominationId",
                table: "EvaluationRunInputs",
                column: "CompoundNominationId");

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationRunInputs_EvaluationRunId",
                table: "EvaluationRunInputs",
                column: "EvaluationRunId");

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationRunInputs_ExperimentalResultId",
                table: "EvaluationRunInputs",
                column: "ExperimentalResultId");

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationRunInputs_PredictionRecordId",
                table: "EvaluationRunInputs",
                column: "PredictionRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationRunInputs_ReconciliationResultId",
                table: "EvaluationRunInputs",
                column: "ReconciliationResultId");

            migrationBuilder.CreateIndex(
                name: "IX_EvaluationRuns_EvaluationPlanId",
                table: "EvaluationRuns",
                column: "EvaluationPlanId");

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentalResults_AssayDefinitionId",
                table: "ExperimentalResults",
                column: "AssayDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentalResults_CompoundId_AssayDefinitionId",
                table: "ExperimentalResults",
                columns: new[] { "CompoundId", "AssayDefinitionId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentalResults_DiscoveryCycleId",
                table: "ExperimentalResults",
                column: "DiscoveryCycleId");

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentalResults_ImportBatchId",
                table: "ExperimentalResults",
                column: "ImportBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentalResults_RawSourceRecordId",
                table: "ExperimentalResults",
                column: "RawSourceRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentalResults_ResearchProgramId_DiscoveryCycleId",
                table: "ExperimentalResults",
                columns: new[] { "ResearchProgramId", "DiscoveryCycleId" });

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentalResults_ScientificTargetId",
                table: "ExperimentalResults",
                column: "ScientificTargetId");

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentalResults_SupersedesResultId",
                table: "ExperimentalResults",
                column: "SupersedesResultId",
                unique: true,
                filter: "\"SupersedesResultId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ImportBatches_DiscoveryCycleId",
                table: "ImportBatches",
                column: "DiscoveryCycleId");

            migrationBuilder.CreateIndex(
                name: "IX_ImportBatches_ResearchProgramId",
                table: "ImportBatches",
                column: "ResearchProgramId");

            migrationBuilder.CreateIndex(
                name: "IX_ImportBatches_SourceFileSha256",
                table: "ImportBatches",
                column: "SourceFileSha256");

            migrationBuilder.CreateIndex(
                name: "UX_ImportBatches_ImportIdentity",
                table: "ImportBatches",
                columns: new[] { "SourceDatasetId", "SourceFileSha256", "MappingVersion", "Kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModelProviders_Name",
                table: "ModelProviders",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModelVersions_ModelProviderId_ModelName_Version",
                table: "ModelVersions",
                columns: new[] { "ModelProviderId", "ModelName", "Version" },
                unique: true,
                filter: "\"Version\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PredictionBatches_DiscoveryCycleId",
                table: "PredictionBatches",
                column: "DiscoveryCycleId");

            migrationBuilder.CreateIndex(
                name: "IX_PredictionBatches_ImportBatchId",
                table: "PredictionBatches",
                column: "ImportBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_PredictionBatches_ModelVersionId",
                table: "PredictionBatches",
                column: "ModelVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_PredictionBatches_ResearchProgramId_DiscoveryCycleId",
                table: "PredictionBatches",
                columns: new[] { "ResearchProgramId", "DiscoveryCycleId" });

            migrationBuilder.CreateIndex(
                name: "IX_PredictionRecords_CompoundId",
                table: "PredictionRecords",
                column: "CompoundId");

            migrationBuilder.CreateIndex(
                name: "IX_PredictionRecords_CompoundNominationId",
                table: "PredictionRecords",
                column: "CompoundNominationId");

            migrationBuilder.CreateIndex(
                name: "IX_PredictionRecords_PredictionBatchId",
                table: "PredictionRecords",
                column: "PredictionBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_PredictionRecords_RawSourceRecordId",
                table: "PredictionRecords",
                column: "RawSourceRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_PredictionRecords_ScientificTargetId",
                table: "PredictionRecords",
                column: "ScientificTargetId");

            migrationBuilder.CreateIndex(
                name: "IX_PredictionRecords_SupersedesPredictionId",
                table: "PredictionRecords",
                column: "SupersedesPredictionId",
                unique: true,
                filter: "\"SupersedesPredictionId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RawSourceRecords_RawContentSha256",
                table: "RawSourceRecords",
                column: "RawContentSha256");

            migrationBuilder.CreateIndex(
                name: "UX_RawSourceRecords_FileRow",
                table: "RawSourceRecords",
                columns: new[] { "ImportBatchId", "RowNumber" },
                unique: true,
                filter: "\"SheetName\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "UX_RawSourceRecords_SheetRow",
                table: "RawSourceRecords",
                columns: new[] { "ImportBatchId", "SheetName", "RowNumber" },
                unique: true,
                filter: "\"SheetName\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationResults_CompoundNominationId",
                table: "ReconciliationResults",
                column: "CompoundNominationId");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationResults_EvaluationPlanId_MatchState",
                table: "ReconciliationResults",
                columns: new[] { "EvaluationPlanId", "MatchState" });

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationResults_ExperimentalResultId",
                table: "ReconciliationResults",
                column: "ExperimentalResultId");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationResults_PredictionRecordId",
                table: "ReconciliationResults",
                column: "PredictionRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_ResearchPrograms_DataClassification",
                table: "ResearchPrograms",
                column: "DataClassification");

            migrationBuilder.CreateIndex(
                name: "IX_ResearchPrograms_Key",
                table: "ResearchPrograms",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ResearchPrograms_PrimaryTargetId",
                table: "ResearchPrograms",
                column: "PrimaryTargetId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewDecisions_ReconciliationResultId",
                table: "ReviewDecisions",
                column: "ReconciliationResultId");

            migrationBuilder.CreateIndex(
                name: "IX_ReviewDecisions_ValidationFindingId",
                table: "ReviewDecisions",
                column: "ValidationFindingId");

            migrationBuilder.CreateIndex(
                name: "IX_ScientificTargets_Key",
                table: "ScientificTargets",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScientificTargets_ProteinAccession",
                table: "ScientificTargets",
                column: "ProteinAccession");

            migrationBuilder.CreateIndex(
                name: "IX_SourceDatasets_DataClassification",
                table: "SourceDatasets",
                column: "DataClassification");

            migrationBuilder.CreateIndex(
                name: "IX_SourceDatasets_Key",
                table: "SourceDatasets",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ValidationFindings_ExperimentalResultId",
                table: "ValidationFindings",
                column: "ExperimentalResultId");

            migrationBuilder.CreateIndex(
                name: "IX_ValidationFindings_ImportBatchId",
                table: "ValidationFindings",
                column: "ImportBatchId");

            migrationBuilder.CreateIndex(
                name: "IX_ValidationFindings_PredictionRecordId",
                table: "ValidationFindings",
                column: "PredictionRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_ValidationFindings_RawSourceRecordId",
                table: "ValidationFindings",
                column: "RawSourceRecordId");

            migrationBuilder.CreateIndex(
                name: "IX_ValidationFindings_ReconciliationResultId",
                table: "ValidationFindings",
                column: "ReconciliationResultId");

            migrationBuilder.CreateIndex(
                name: "IX_ValidationFindings_RuleCode_Status",
                table: "ValidationFindings",
                columns: new[] { "RuleCode", "Status" });

            EvidenceProtectionTriggers.Create(migrationBuilder);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            EvidenceProtectionTriggers.Drop(migrationBuilder);

            migrationBuilder.DropTable(
                name: "AuditEvents");

            migrationBuilder.DropTable(
                name: "CompoundIdentifiers");

            migrationBuilder.DropTable(
                name: "EvaluationRunInputs");

            migrationBuilder.DropTable(
                name: "ReviewDecisions");

            migrationBuilder.DropTable(
                name: "EvaluationRuns");

            migrationBuilder.DropTable(
                name: "ValidationFindings");

            migrationBuilder.DropTable(
                name: "ReconciliationResults");

            migrationBuilder.DropTable(
                name: "EvaluationPlans");

            migrationBuilder.DropTable(
                name: "ExperimentalResults");

            migrationBuilder.DropTable(
                name: "PredictionRecords");

            migrationBuilder.DropTable(
                name: "AssayDefinitions");

            migrationBuilder.DropTable(
                name: "CompoundNominations");

            migrationBuilder.DropTable(
                name: "PredictionBatches");

            migrationBuilder.DropTable(
                name: "Compounds");

            migrationBuilder.DropTable(
                name: "RawSourceRecords");

            migrationBuilder.DropTable(
                name: "ModelVersions");

            migrationBuilder.DropTable(
                name: "ImportBatches");

            migrationBuilder.DropTable(
                name: "ModelProviders");

            migrationBuilder.DropTable(
                name: "DiscoveryCycles");

            migrationBuilder.DropTable(
                name: "SourceDatasets");

            migrationBuilder.DropTable(
                name: "ResearchPrograms");

            migrationBuilder.DropTable(
                name: "ScientificTargets");
        }
    }
}
