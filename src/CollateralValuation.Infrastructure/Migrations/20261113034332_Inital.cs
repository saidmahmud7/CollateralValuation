using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CollateralValuation.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Inital : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "audit_log",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    UserName = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Action = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    EntityType = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    EntityId = table.Column<Guid>(type: "uuid", nullable: true),
                    Details = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_audit_log", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "branches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    City = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    District = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Street = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DirectorFullName = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    DirectorPhone = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DirectorEmail = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_branches", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ref_adjustment_rules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    MinPercent = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    MaxPercent = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DefaultPercent = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    Hint = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ref_adjustment_rules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ref_car_brands",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CountryGroup = table.Column<int>(type: "integer", nullable: false),
                    Country = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ref_car_brands", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ref_coefficients",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Category = table.Column<int>(type: "integer", nullable: false),
                    CountryGroup = table.Column<int>(type: "integer", nullable: false),
                    AgeBucket = table.Column<int>(type: "integer", nullable: false),
                    Coefficient = table.Column<decimal>(type: "numeric(5,3)", precision: 5, scale: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ref_coefficients", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "valuation_settings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    MileageThreshold = table.Column<int>(type: "integer", nullable: false),
                    MileageAdjustmentPercent = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    YearDiff1To2Percent = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    YearDiffOver2Percent = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    MinorDamagePercent = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    NoticeableDamagePercent = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    SeriousDamagePercent = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    DefaultRoundingStep = table.Column<int>(type: "integer", nullable: false),
                    PassengerManualMin = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    PassengerManualMax = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    OutOfTableMaxCoefficient = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_valuation_settings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Login = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    PasswordHash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    FullName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Position = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Phone = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Email = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Role = table.Column<int>(type: "integer", nullable: false),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_users", x => x.Id);
                    table.ForeignKey(
                        name: "FK_users_branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "collateral_cases",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    BranchId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreditExpertId = table.Column<Guid>(type: "uuid", nullable: false),
                    Pledgor_FullName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Pledgor_Phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    RejectReason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    IsProblemLoan = table.Column<bool>(type: "boolean", nullable: false),
                    LastValuationDate = table.Column<DateOnly>(type: "date", nullable: true),
                    NextRevaluationDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CurrentCollateralValueTjs = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_collateral_cases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_collateral_cases_branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_collateral_cases_users_CreditExpertId",
                        column: x => x.CreditExpertId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "case_real_estates",
                columns: table => new
                {
                    CollateralCaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    City = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    District = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Address = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Latitude = table.Column<double>(type: "double precision", nullable: true),
                    Longitude = table.Column<double>(type: "double precision", nullable: true),
                    Market = table.Column<int>(type: "integer", nullable: true),
                    TotalFloors = table.Column<int>(type: "integer", nullable: true),
                    Floor = table.Column<int>(type: "integer", nullable: true),
                    Rooms = table.Column<int>(type: "integer", nullable: true),
                    TotalArea = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    LandArea = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    UsefulArea = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    TechnicalCondition = table.Column<int>(type: "integer", nullable: true),
                    WallMaterial = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_case_real_estates", x => x.CollateralCaseId);
                    table.ForeignKey(
                        name: "FK_case_real_estates_collateral_cases_CollateralCaseId",
                        column: x => x.CollateralCaseId,
                        principalTable: "collateral_cases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "case_vehicles",
                columns: table => new
                {
                    CollateralCaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Category = table.Column<int>(type: "integer", nullable: false),
                    Brand = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: false),
                    FuelType = table.Column<int>(type: "integer", nullable: false),
                    Mileage = table.Column<int>(type: "integer", nullable: false),
                    MileageUnit = table.Column<int>(type: "integer", nullable: false),
                    EngineVolumeCc = table.Column<int>(type: "integer", nullable: true),
                    Vin = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    PlateNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Color = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    TechPassportNumber = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    TechPassportVin = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    BodyType = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CountryGroup = table.Column<int>(type: "integer", nullable: false),
                    Condition = table.Column<int>(type: "integer", nullable: false),
                    DamageLevel = table.Column<int>(type: "integer", nullable: false),
                    Latitude = table.Column<double>(type: "double precision", nullable: true),
                    Longitude = table.Column<double>(type: "double precision", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_case_vehicles", x => x.CollateralCaseId);
                    table.ForeignKey(
                        name: "FK_case_vehicles_collateral_cases_CollateralCaseId",
                        column: x => x.CollateralCaseId,
                        principalTable: "collateral_cases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "reminders",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CollateralCaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsResolved = table.Column<bool>(type: "boolean", nullable: false),
                    ResolvedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reminders", x => x.Id);
                    table.ForeignKey(
                        name: "FK_reminders_collateral_cases_CollateralCaseId",
                        column: x => x.CollateralCaseId,
                        principalTable: "collateral_cases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "vehicle_valuations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CollateralCaseId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsRevaluation = table.Column<bool>(type: "boolean", nullable: false),
                    ValuationDate = table.Column<DateOnly>(type: "date", nullable: false),
                    City = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UsdRate = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    RateSource = table.Column<int>(type: "integer", nullable: true),
                    RoundingStep = table.Column<int>(type: "integer", nullable: false),
                    BaseCoefficient = table.Column<decimal>(type: "numeric(5,3)", precision: 5, scale: 3, nullable: true),
                    Coefficient = table.Column<decimal>(type: "numeric(5,3)", precision: 5, scale: 3, nullable: true),
                    CoefficientIsManual = table.Column<bool>(type: "boolean", nullable: false),
                    CoefficientJustification = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    JustificationFactors = table.Column<int[]>(type: "integer[]", nullable: false),
                    AverageAdjustedPriceTjs = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    FairValueTjs = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    FairValueUsd = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    CollateralValueTjs = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    CollateralValueUsd = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    BlockReasons = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    AppraiserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ApprovedById = table.Column<Guid>(type: "uuid", nullable: true),
                    ApprovedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ReturnComment = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    PledgorConsentSigned = table.Column<bool>(type: "boolean", nullable: false),
                    PledgorConsentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ColvirReference = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    SentToColvirAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vehicle_valuations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_vehicle_valuations_collateral_cases_CollateralCaseId",
                        column: x => x.CollateralCaseId,
                        principalTable: "collateral_cases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_vehicle_valuations_users_AppraiserId",
                        column: x => x.AppraiserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_vehicle_valuations_users_ApprovedById",
                        column: x => x.ApprovedById,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "attachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CollateralCaseId = table.Column<Guid>(type: "uuid", nullable: true),
                    ValuationId = table.Column<Guid>(type: "uuid", nullable: true),
                    AnalogId = table.Column<Guid>(type: "uuid", nullable: true),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    TitleDocumentType = table.Column<int>(type: "integer", nullable: true),
                    FileName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    ContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Size = table.Column<long>(type: "bigint", nullable: false),
                    StoragePath = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    UploadedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UploadedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_attachments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_attachments_collateral_cases_CollateralCaseId",
                        column: x => x.CollateralCaseId,
                        principalTable: "collateral_cases",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_attachments_vehicle_valuations_ValuationId",
                        column: x => x.ValuationId,
                        principalTable: "vehicle_valuations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "valuation_analogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ValuationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Order = table.Column<int>(type: "integer", nullable: false),
                    Url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Brand = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Model = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: false),
                    EngineVolumeCc = table.Column<int>(type: "integer", nullable: true),
                    FuelType = table.Column<int>(type: "integer", nullable: false),
                    Mileage = table.Column<int>(type: "integer", nullable: false),
                    Condition = table.Column<int>(type: "integer", nullable: false),
                    PriceTjs = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Adjustments_SaleConditions = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    Adjustments_Year = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    Adjustments_Condition = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    Adjustments_Engine = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    Adjustments_Technical = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    Adjustments_Body = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    Adjustments_Mileage = table.Column<decimal>(type: "numeric(7,2)", precision: 7, scale: 2, nullable: false),
                    PriceUsd = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    AfterSaleConditions = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    AfterYear = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    AfterCondition = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    AfterEngine = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    AfterTechnical = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    AfterBody = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true),
                    AdjustedPriceTjs = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_valuation_analogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_valuation_analogs_vehicle_valuations_ValuationId",
                        column: x => x.ValuationId,
                        principalTable: "vehicle_valuations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "valuation_stop_factors",
                columns: table => new
                {
                    VehicleValuationId = table.Column<Guid>(type: "uuid", nullable: false),
                    VinMismatch = table.Column<bool>(type: "boolean", nullable: false),
                    ElementDamageOver40Percent = table.Column<bool>(type: "boolean", nullable: false),
                    ThroughDamageOrTears = table.Column<bool>(type: "boolean", nullable: false),
                    Corrosion = table.Column<bool>(type: "boolean", nullable: false),
                    EngineDoesNotStart = table.Column<bool>(type: "boolean", nullable: false),
                    PlateOrVinMissing = table.Column<bool>(type: "boolean", nullable: false),
                    NumbersUnidentifiable = table.Column<bool>(type: "boolean", nullable: false),
                    HighWearOrNotWorking = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_valuation_stop_factors", x => x.VehicleValuationId);
                    table.ForeignKey(
                        name: "FK_valuation_stop_factors_vehicle_valuations_VehicleValuationId",
                        column: x => x.VehicleValuationId,
                        principalTable: "vehicle_valuations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_attachments_AnalogId",
                table: "attachments",
                column: "AnalogId");

            migrationBuilder.CreateIndex(
                name: "IX_attachments_CollateralCaseId",
                table: "attachments",
                column: "CollateralCaseId");

            migrationBuilder.CreateIndex(
                name: "IX_attachments_ValuationId",
                table: "attachments",
                column: "ValuationId");

            migrationBuilder.CreateIndex(
                name: "IX_audit_log_EntityType_EntityId",
                table: "audit_log",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_audit_log_Timestamp",
                table: "audit_log",
                column: "Timestamp");

            migrationBuilder.CreateIndex(
                name: "IX_branches_Code",
                table: "branches",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_case_vehicles_PlateNumber",
                table: "case_vehicles",
                column: "PlateNumber");

            migrationBuilder.CreateIndex(
                name: "IX_case_vehicles_Vin",
                table: "case_vehicles",
                column: "Vin");

            migrationBuilder.CreateIndex(
                name: "IX_collateral_cases_BranchId",
                table: "collateral_cases",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_collateral_cases_CreditExpertId",
                table: "collateral_cases",
                column: "CreditExpertId");

            migrationBuilder.CreateIndex(
                name: "IX_collateral_cases_NextRevaluationDate",
                table: "collateral_cases",
                column: "NextRevaluationDate");

            migrationBuilder.CreateIndex(
                name: "IX_collateral_cases_Number",
                table: "collateral_cases",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_collateral_cases_Status",
                table: "collateral_cases",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ref_adjustment_rules_Type",
                table: "ref_adjustment_rules",
                column: "Type",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ref_car_brands_Name",
                table: "ref_car_brands",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ref_coefficients_Category_CountryGroup_AgeBucket",
                table: "ref_coefficients",
                columns: new[] { "Category", "CountryGroup", "AgeBucket" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_reminders_CollateralCaseId_DueDate",
                table: "reminders",
                columns: new[] { "CollateralCaseId", "DueDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_users_BranchId",
                table: "users",
                column: "BranchId");

            migrationBuilder.CreateIndex(
                name: "IX_users_Login",
                table: "users",
                column: "Login",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_valuation_analogs_ValuationId",
                table: "valuation_analogs",
                column: "ValuationId");

            migrationBuilder.CreateIndex(
                name: "IX_vehicle_valuations_AppraiserId",
                table: "vehicle_valuations",
                column: "AppraiserId");

            migrationBuilder.CreateIndex(
                name: "IX_vehicle_valuations_ApprovedById",
                table: "vehicle_valuations",
                column: "ApprovedById");

            migrationBuilder.CreateIndex(
                name: "IX_vehicle_valuations_CollateralCaseId",
                table: "vehicle_valuations",
                column: "CollateralCaseId");

            migrationBuilder.CreateIndex(
                name: "IX_vehicle_valuations_Number",
                table: "vehicle_valuations",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_vehicle_valuations_Status",
                table: "vehicle_valuations",
                column: "Status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "attachments");

            migrationBuilder.DropTable(
                name: "audit_log");

            migrationBuilder.DropTable(
                name: "case_real_estates");

            migrationBuilder.DropTable(
                name: "case_vehicles");

            migrationBuilder.DropTable(
                name: "ref_adjustment_rules");

            migrationBuilder.DropTable(
                name: "ref_car_brands");

            migrationBuilder.DropTable(
                name: "ref_coefficients");

            migrationBuilder.DropTable(
                name: "reminders");

            migrationBuilder.DropTable(
                name: "valuation_analogs");

            migrationBuilder.DropTable(
                name: "valuation_settings");

            migrationBuilder.DropTable(
                name: "valuation_stop_factors");

            migrationBuilder.DropTable(
                name: "vehicle_valuations");

            migrationBuilder.DropTable(
                name: "collateral_cases");

            migrationBuilder.DropTable(
                name: "users");

            migrationBuilder.DropTable(
                name: "branches");
        }
    }
}
