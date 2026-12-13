using System;
using System.IO;
using System.Diagnostics;
using System.Windows.Forms;
using System.Drawing;
using System.Reflection;
using System.Security.Principal;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Threading;
using System.Globalization;
using System.Media;
using System.Runtime.InteropServices;
using System.Net;
using System.Xml;
using System.Xml.Schema;
using System.Xml.Serialization;
using System.Linq;

// The build script derives assembly version metadata from the latest patch-notes heading.
[assembly: AssemblyTitle("AhBi_WimToolkit")]
[assembly: AssemblyDescription("Developer: AhBiYout | GitHub: https://github.com/ahbiyout-all/AhBi_WimToolkit | Blog: https://ahbiyoutvibe.blogspot.com/")]
[assembly: AssemblyCompany("AhBiYout")]
[assembly: AssemblyProduct("AhBi_WimToolkit")]
[assembly: AssemblyCopyright("Copyright (c) 2026 AhBiYout")]
[assembly: AssemblyTrademark("AhBiYout")]

namespace WimSplitterApp
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            // 실행 시 관리자 권한 자동 확인 및 승인 요청 (DISM 오류 740 방지)
            WindowsIdentity identity = WindowsIdentity.GetCurrent();
            WindowsPrincipal principal = new WindowsPrincipal(identity);
            if (!principal.IsInRole(WindowsBuiltInRole.Administrator))
            {
                string argStr = "";
                if (args != null && args.Length > 0) {
                    List<string> quoted = new List<string>();
                    foreach (string a in args) quoted.Add("\"" + a + "\"");
                    argStr = string.Join(" ", quoted.ToArray());
                }
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = Application.ExecutablePath,
                    Arguments = argStr,
                    UseShellExecute = true,
                    Verb = "runas"
                };
                try
                {
                    Process.Start(psi);
                }
                catch
                {
                    MessageBox.Show("DISM 작업을 실행하려면 관리자 권한 승인이 필요합니다.", "관리자 권한 필요", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                return;
            }

            string initialFile = (args != null && args.Length > 0 && File.Exists(args[0])) ? args[0] : null;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(initialFile));
        }
    }

    public class MainForm : Form
    {
        private const string GitHubRepositoryUrl = "https://github.com/ahbiyout-all/AhBi_WimToolkit";
        private const string GitHubReleaseApiUrl = "https://api.github.com/repos/ahbiyout-all/AhBi_WimToolkit/releases/latest";
        private const string GitHubReleasesUrl = "https://github.com/ahbiyout-all/AhBi_WimToolkit/releases";

        private sealed class ReleaseInfo
        {
            public Version Version;
            public string Tag;
            public string Url;
        }

        private struct NativeSystemInfo
        {
            public ushort ProcessorArchitecture;
            public ushort Reserved;
            public uint PageSize;
            public IntPtr MinimumApplicationAddress;
            public IntPtr MaximumApplicationAddress;
            public IntPtr ActiveProcessorMask;
            public uint NumberOfProcessors;
            public uint ProcessorType;
            public uint AllocationGranularity;
            public ushort ProcessorLevel;
            public ushort ProcessorRevision;
        }

        private sealed class CapturePreflightEstimate
        {
            public bool IsAdministrator;
            public bool SourceExists;
            public bool OutputDirectoryExists;
            public bool SourceVolumeAvailable;
            public bool OutputVolumeAvailable;
            public bool OutputVolumeWritable;
            public bool TempDirectoryWritable;
            public bool SourceIsActiveWindows;
            public bool OutputExists;
            public bool OutputLocked;
            public bool MountedOutputConflict;
            public bool SourceUsageKnown;
            public long SourceVolumeUsedBytes;
            public long OutputAvailableBytes;
            public long TempAvailableBytes;
            public long ExistingOutputBytes;
            public long PlannedBytes;
            public string OutputLockStatus;
            public string BlockingReason;
            public string MountedImageStatus;
            public string Report;
        }

        private sealed class CaptureOsSourceChoice
        {
            public string RootPath;
            public string VolumeLabel;
            public string FileSystem;
            public string DriveType;
            public int DiskNumber;
            public int PartitionNumber;
            public string PartitionType;
            public string BusType;
            public string QueryError;
            public bool IsSystemDisk;
            public bool IsBootDisk;
            public bool IsOfflineDisk;
            public bool IsEfiPartition;
            public bool IsRecoveryPartition;
            public bool IsAccessible;
            public bool HasWindowsDirectory;
            public bool HasSystem32Directory;
            public bool HasWinSxSDirectory;
            public bool HasSystemHiveMarker;
            public bool IsCurrentWindows;
            public string InstallationState;
            public string BlockReason;

            public bool IsEligible { get { return string.IsNullOrEmpty(BlockReason); } }

            public override string ToString()
            {
                return GetDisplayString(false);
            }

            public string GetDisplayString(bool english)
            {
                string volume = string.IsNullOrWhiteSpace(VolumeLabel)
                    ? (english ? "(no label)" : "(레이블 없음)") : VolumeLabel.Trim();
                string identity = DiskNumber >= 0 && PartitionNumber >= 0
                    ? string.Format(CultureInfo.InvariantCulture,
                        english ? " · Disk {0} / Partition {1}" : " · 디스크 {0} / 파티션 {1}", DiskNumber, PartitionNumber)
                    : (english ? " · disk/partition identity unknown" : " · 디스크/파티션 식별 정보 없음");
                string status = string.IsNullOrEmpty(InstallationState) ? "Unknown" : InstallationState;
                if (!english) {
                    if (status == "Current Windows") status = "현재 Windows";
                    else if (status == "Offline Windows") status = "오프라인 Windows";
                    else if (status == "Unknown (partial OS markers)") status = "알 수 없음 (OS 표식 일부)";
                    else if (status == "Unknown (no OS markers)") status = "알 수 없음 (OS 표식 없음)";
                    else if (status == "Unknown") status = "알 수 없음";
                }
                string driveType = string.IsNullOrWhiteSpace(DriveType)
                    ? (english ? "Drive type unknown" : "드라이브 유형 알 수 없음") : DriveType;
                if (!english) {
                    if (driveType == "Fixed") driveType = "고정";
                    else if (driveType == "Removable") driveType = "이동식";
                    else if (driveType == "Network") driveType = "네트워크";
                }
                string reason = IsEligible ? "" : (english ? " · BLOCKED: " : " · 차단: ") +
                    GetCaptureOsSourceBlockReasonText(BlockReason, english);
                return string.Format(CultureInfo.InvariantCulture, "{0} · {1} · {2} · {3}{4}{5}",
                    RootPath, volume, driveType,
                    status, identity, reason);
            }
        }

        private sealed class DiskPartitionInfo
        {
            public int DiskNumber;
            public int PartitionNumber;
            public string DriveLetter;
            public string GptType;
            public string MbrType;
            public bool IsActive;
            public long SizeBytes;
            public string FileSystem;
            public string VolumeLabel;
            public string PartitionStyle;
            public bool IsSystemDisk;
            public List<string> AccessPaths;

            public bool IsEfiSystemPartition
            {
                get { return string.Equals(GptType, "c12a7328-f81f-11d2-ba4b-00a0c93ec93b", StringComparison.OrdinalIgnoreCase); }
            }
        }

        private sealed class DiskInitializationTarget
        {
            public int DiskNumber;
            public string Model;
            public string SerialNumber;
            public string UniqueId;
            public string BusType;
            public long SizeBytes;
            public string PartitionStyle;
            public bool IsSystemDisk;
            public bool IsBootDisk;
            public bool IsOffline;
            public bool IsReadOnly;
            public bool IsClustered;
            public bool IsRemovable;
            public bool IsExternal;
            public string MediaClassification;
            public string ClassificationEvidence;
            public bool IsPhysicalDeviceVerified;
            public bool IsOnline;
            public bool IsHealthy;
            public bool IsDynamic;
            public bool IsCurrentWindowsDisk;
            public long LogicalSectorSize;
            public long PhysicalSectorSize;
            public string OperationalStatus;
            public int PartitionCount;
            public string PartitionFingerprint;
            public string DriveSummary;
            public string PartitionInventoryError;

            public override string ToString()
            {
                return ToDisplayString(true);
            }

            public string ToShortDisplayString(bool english)
            {
                string model = string.IsNullOrWhiteSpace(Model)
                    ? (english ? "(unknown model)" : "(모델 확인 안 됨)")
                    : Model.Trim();
                model = model.Replace('\r', ' ').Replace('\n', ' ');
                if (model.Length > 16) model = model.Substring(0, 13) + "...";
                string style = string.IsNullOrWhiteSpace(PartitionStyle)
                    ? (english ? "unknown" : "불명")
                    : PartitionStyle.Trim();
                string media = string.Equals(MediaClassification, "External", StringComparison.OrdinalIgnoreCase)
                    ? (english ? "External/USB" : "외장/USB")
                    : string.Equals(MediaClassification, "Internal", StringComparison.OrdinalIgnoreCase)
                        ? (english ? "Internal" : "내장")
                        : (english ? "Unknown media" : "매체 구분 불명");
                string partitionSummary = GetPartitionRolesSummary(english);
                string partitions = english
                    ? (partitionSummary == "none" ? "Partitions none" :
                        partitionSummary == "Structure unavailable" ? "Structure unavailable" : partitionSummary)
                    : (partitionSummary == "없음" ? "파티션 없음" :
                        partitionSummary == "구조 확인 불가" ? "구조 확인 불가" : partitionSummary);
                string identity = string.Format(CultureInfo.InvariantCulture, english
                    ? "Disk {0} · {1} · {2:N1} GB"
                    : "디스크 {0} · {1} · {2:N1} GB",
                    DiskNumber, model, SizeBytes / (1024.0 * 1024.0 * 1024.0));
                return identity + Environment.NewLine + media + " · " + style + " · " + partitions;
            }

            public string GetPartitionRolesSummary(bool english)
            {
                if (PartitionCount < 0 || !string.IsNullOrEmpty(PartitionInventoryError))
                    return english ? "Structure unavailable" : "구조 확인 불가";
                if (PartitionCount == 0) return english ? "none" : "없음";
                if (string.IsNullOrEmpty(PartitionFingerprint)) return english ? "Structure unavailable" : "구조 확인 불가";
                List<Tuple<int, string>> roles = new List<Tuple<int, string>>();
                foreach (string partition in PartitionFingerprint.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) {
                    string[] fields = partition.Split(',');
                    int number;
                    if (fields.Length < 7 || !int.TryParse(fields[0], NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out number) || number < 1)
                        return english ? "Structure unavailable" : "구조 확인 불가";
                    long sizeBytes;
                    bool isActive;
                    if (!long.TryParse(fields[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out sizeBytes) ||
                        !bool.TryParse(fields[5], out isActive))
                        return english ? "Structure unavailable" : "구조 확인 불가";
                    string fileSystem = fields[6].Trim();
                    string volumeLabel = "";
                    bool hasWindowsMarker = false;
                    if (fields.Length > 7 && !string.IsNullOrEmpty(fields[7])) {
                        try { volumeLabel = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(fields[7])); }
                        catch (Exception) { return english ? "Structure unavailable" : "구조 확인 불가"; }
                    }
                    if (fields.Length > 8 && !bool.TryParse(fields[8], out hasWindowsMarker))
                        return english ? "Structure unavailable" : "구조 확인 불가";
                    string role = GetDiskInitializationPartitionRole(fields[1], fields[2], fields[3],
                        isActive, fileSystem, volumeLabel, hasWindowsMarker, english);
                    roles.Add(Tuple.Create(number, role));
                }
                if (roles.Count != PartitionCount ||
                    roles.Select(item => item.Item1).Distinct().Count() != PartitionCount)
                    return english ? "Structure unavailable" : "구조 확인 불가";
                return string.Join("+", roles.OrderBy(item => item.Item1).Select(item => item.Item2).ToArray());
            }

            private static string GetDiskInitializationPartitionRole(string type, string gptType, string mbrType,
                bool isActive, string fileSystem, string volumeLabel, bool hasWindowsMarker, bool english)
            {
                const string efiGuid = "c12a7328-f81f-11d2-ba4b-00a0c93ec93b";
                const string msrGuid = "e3c9e316-0b5c-4db8-817d-f92df00215ae";
                const string recoveryGuid = "de94bba4-06d1-4d40-a16a-bfd50179d6ac";
                const string basicDataGuid = "ebd0a0a2-b9e5-4433-87c0-68b6b72699c7";
                string normalizedType = (type ?? "").Trim();
                string normalizedGpt = (gptType ?? "").Trim().Trim('{', '}');
                string normalizedMbr = (mbrType ?? "").Trim().ToLowerInvariant();
                string normalizedFileSystem = (fileSystem ?? "").Trim();
                string normalizedLabel = (volumeLabel ?? "").Trim();
                bool recognizedDataType =
                    string.Equals(normalizedType, "Basic", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(normalizedGpt, basicDataGuid, StringComparison.OrdinalIgnoreCase) ||
                    normalizedMbr == "0x07" || normalizedMbr == "07";
                if (string.Equals(normalizedGpt, efiGuid, StringComparison.OrdinalIgnoreCase))
                    return "EFI";
                if (string.Equals(normalizedGpt, msrGuid, StringComparison.OrdinalIgnoreCase))
                    return "MSR";
                if (string.Equals(normalizedGpt, recoveryGuid, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(normalizedType, "Recovery", StringComparison.OrdinalIgnoreCase) ||
                    normalizedMbr == "0x27" || normalizedMbr == "27" ||
                    (recognizedDataType && !string.IsNullOrWhiteSpace(normalizedFileSystem) &&
                        string.Equals(normalizedLabel, "Recovery", StringComparison.OrdinalIgnoreCase)))
                    return english ? "Recovery" : "복구";
                if (isActive) return english ? "System" : "시스템";
                if (hasWindowsMarker) return "Windows";
                if (string.Equals(normalizedType, "System", StringComparison.OrdinalIgnoreCase))
                    return english ? "System" : "시스템";
                if (recognizedDataType && !string.IsNullOrWhiteSpace(normalizedFileSystem))
                    return english ? "Data" : "데이터";
                return english ? "Unclassified" : "미분류";
            }

            public string GetPartitionNumbersSummary(bool english)
            {
                if (PartitionCount < 0 || !string.IsNullOrEmpty(PartitionInventoryError))
                    return english ? "unknown" : "확인 불가";
                if (PartitionCount == 0) return english ? "none" : "없음";
                if (string.IsNullOrEmpty(PartitionFingerprint)) return english ? "unknown" : "확인 불가";
                List<int> numbers = new List<int>();
                foreach (string partition in PartitionFingerprint.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) {
                    string[] fields = partition.Split(',');
                    int number;
                    if (fields.Length < 1 || !int.TryParse(fields[0], NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out number) || number < 1) {
                        return english ? "unknown" : "확인 불가";
                    }
                    numbers.Add(number);
                }
                if (numbers.Count != PartitionCount) return english ? "unknown" : "확인 불가";
                return string.Join("+", numbers.OrderBy(number => number)
                    .Select(number => number.ToString(CultureInfo.InvariantCulture)).ToArray());
            }

            public string ToDisplayString(bool english)
            {
                string state = IsOffline || !IsOnline
                    ? (english ? "OFFLINE/NOT READY" : "오프라인/준비 안 됨")
                    : (english ? "ONLINE" : "온라인");
                state += IsHealthy
                    ? (english ? " · HEALTHY" : " · 정상")
                    : (english ? " · HEALTH UNKNOWN/UNHEALTHY" : " · 상태 불명/비정상");
                if (!string.IsNullOrWhiteSpace(OperationalStatus)) state += " · " + OperationalStatus;
                if (IsSystemDisk) state += english ? " · SYSTEM" : " · 시스템";
                if (IsBootDisk) state += english ? " · BOOT" : " · 부팅";
                if (IsCurrentWindowsDisk) state += english ? " · WINDOWS" : " · Windows";
                state += string.Equals(MediaClassification, "Internal", StringComparison.OrdinalIgnoreCase)
                    ? (english ? " · INTERNAL" : " · 내장")
                    : string.Equals(MediaClassification, "External", StringComparison.OrdinalIgnoreCase)
                        ? (english ? " · EXTERNAL/USB" : " · 외장/USB")
                        : (english ? " · MEDIA UNKNOWN" : " · 매체 구분 불명");
                if (!IsPhysicalDeviceVerified) state += english ? " · DEVICE UNKNOWN" : " · 장치 불명";
                string unknownModel = english ? "(unknown model)" : "(모델 확인 안 됨)";
                string unknownBus = english ? "unknown bus" : "버스 확인 안 됨";
                string unknownLayout = english ? "unknown layout" : "레이아웃 확인 안 됨";
                string partitionCount = PartitionCount < 0
                    ? (english ? "partitions unknown" : "파티션 수 확인 안 됨")
                    : PartitionCount.ToString(CultureInfo.InvariantCulture) + (english ? " partitions" : "개 파티션");
                return string.Format(CultureInfo.InvariantCulture, english
                    ? "Disk {0} | {1} | {2:N1} GB | {3} | {4} | {5} | {6}"
                    : "디스크 {0} | {1} | {2:N1} GB | {3} | {4} | {5} | {6}",
                    DiskNumber, string.IsNullOrWhiteSpace(Model) ? unknownModel : Model,
                    SizeBytes / (1024.0 * 1024.0 * 1024.0),
                    string.IsNullOrWhiteSpace(BusType) ? unknownBus : BusType,
                    string.IsNullOrWhiteSpace(PartitionStyle) ? unknownLayout : PartitionStyle, state, partitionCount);
            }
        }

        private sealed class PartitionInitializationChoice
        {
            public DiskInitializationTarget Target;
            public string BlockReason;
            public bool IsEnglish;
            public override string ToString()
            {
                return Target == null
                    ? (IsEnglish ? "(unknown disk)" : "(알 수 없는 디스크)")
                    : Target.ToShortDisplayString(IsEnglish);
            }

        }

        private sealed class PartitionInitializationNumberChoice
        {
            public int DiskNumber;

            public override string ToString()
            {
                return DiskNumber.ToString(CultureInfo.InvariantCulture);
            }
        }

        private sealed class BootPartitionSelection
        {
            public DiskPartitionInfo Partition;
            public int BootModeIndex;
        }

        private sealed class WimImageIndexInfo
        {
            public int Index;
            public string Name;
            public string Description;
            public string Architecture;
            public string Version;
            public bool IsAll;

            public override string ToString()
            {
                return IsAll ? Name : string.Format("Index {0} — {1}", Index, Name);
            }

            public string ToCommandValue()
            {
                return IsAll ? "all" : Index.ToString(CultureInfo.InvariantCulture);
            }
        }

        private sealed class ApplyReturnState
        {
            public string SourcePath;
            public long SourceLength;
            public DateTime SourceLastWriteUtc;
            public int ImageIndex;
        }

        private struct MainTabPalette
        {
            public Color BackColor;
            public Color ForeColor;
            public Color BorderColor;
        }

        private static readonly Color[] lightTabUnselected = {
            Color.FromArgb(239, 246, 254), Color.FromArgb(240, 247, 239),
            Color.FromArgb(252, 246, 235), Color.FromArgb(248, 241, 249),
            Color.FromArgb(237, 247, 245), Color.FromArgb(246, 243, 235)
        };
        private static readonly Color[] lightTabSelected = {
            Color.FromArgb(216, 233, 251), Color.FromArgb(220, 239, 217),
            Color.FromArgb(246, 231, 202), Color.FromArgb(237, 222, 241),
            Color.FromArgb(214, 237, 231), Color.FromArgb(232, 225, 207)
        };
        private static readonly Color[] darkTabUnselected = {
            Color.FromArgb(55, 71, 89), Color.FromArgb(59, 73, 57),
            Color.FromArgb(81, 67, 47), Color.FromArgb(75, 59, 80),
            Color.FromArgb(51, 73, 69), Color.FromArgb(72, 67, 53)
        };
        private static readonly Color[] darkTabSelected = {
            Color.FromArgb(72, 99, 126), Color.FromArgb(77, 103, 72),
            Color.FromArgb(111, 84, 45), Color.FromArgb(99, 76, 105),
            Color.FromArgb(63, 101, 92), Color.FromArgb(94, 85, 63)
        };

        private sealed class MountedWimInfo
        {
            public string MountDirectory;
            public string ImageFile;
            public string ImageIndex;
            public string ReadWrite;
            public string Status;
        }

        private sealed class UsbTargetInfo
        {
            public string Root;
            public string VolumeLabel;
            public string FileSystem;
            public DriveType DriveType;
            public long TotalBytes;
            public long FreeBytes;
        }

        private sealed class IsoCopyResult
        {
            public int FilesBefore;
            public int FilesCopied;
            public int FilesAfter;
            public int FilesHashVerified;
            public string Error;

            public string Summary
            {
                get {
                    return string.Format(CultureInfo.InvariantCulture,
                        "Files before: {0}; copied: {1}; files after: {2}; SHA-256 verified: {3}",
                        FilesBefore, FilesCopied, FilesAfter, FilesHashVerified);
                }
            }
        }

        private sealed class DeploymentAuditResult
        {
            public bool CapturesActiveWindows;
            public bool InteractiveSession;
            public int UserProfileCount;
            public int PersonalDataDirectoryCount;
            public int ProductKeyRiskCount;
            public int ScheduledTaskRiskCount;
        }

        [XmlRoot("WimSplitterLocalData")]
        public sealed class LocalData
        {
            public List<OperationRecord> Operations = new List<OperationRecord>();
            public List<CaptureProfile> CaptureProfiles = new List<CaptureProfile>();
            public List<AnswerProfile> AnswerProfiles = new List<AnswerProfile>();
        }

        public sealed class AnswerProfile
        {
            public string Name;
            public string Locale;
            public bool CreateLocalAccount;
            public string UserName;
            public string PasswordProtected;
            public string ProductKeyProtected;
            public bool AutoLogon;
            public int PartitionMode;
            public bool WipeDisk;
            public int DiskId;
            public string DriverPath;
            public bool DisableDynamicUpdate;
            public string TargetVersion;
            public string Architecture;
            public bool BypassTpm;
            public bool BypassRam;
            public bool BypassSecureBoot;
            public bool IsBuiltIn;
        }

        public sealed class OperationRecord
        {
            public string Id;
            public string Operation;
            public string State;
            public string StartedUtc;
            public string CompletedUtc;
            public long ElapsedMilliseconds;
            public string SourceProtected;
            public string TargetProtected;
            public string SourceSummary;
            public string TargetSummary;
            public string Index;
            public string Engine;
            public string ResultSummary;
            public string Sha256;
            public string OptionsProtected;
            public string BeforeInventorySummary;
            public string AfterInventorySummary;
            public string BeforeInventoryDetailsProtected;
            public string AfterInventoryDetailsProtected;
        }

        private sealed class DismInventorySnapshot
        {
            public int EntryCount;
            public string Sha256;
            public int ExitCode;
            public string InventoryText;
            public string PersistedDetails;

            public string ToSummary()
            {
                return (EntryCount >= 0 ? EntryCount.ToString(CultureInfo.InvariantCulture) : "unknown") +
                    " entries; SHA-256 " + (Sha256 ?? "");
            }
        }

        public sealed class CaptureProfile
        {
            public string Name;
            public string ImageName;
            public string ImageDescription;
            public int EngineIndex;
            public int CompressionIndex;
            public int Threads;
            public bool? AutoThreads;
            public bool Verify;
            public bool Integrity;
            public bool Exclusions;
            public bool Bootable;
            public int PurposeIndex;
            public string ExclusionProtected;
            public bool IsBuiltIn;
        }

        private bool isDarkMode = false;
        private string currentLang = "ko";
        private bool isWinPe;
        private bool isArm64;
        private string nativeArchitecture = "unknown";
        private string activeWinPeRecoveryLogPath = "";
        private string lastWinPeRecoveryLogError = "";
        private readonly object winPeRecoveryLogLock = new object();
        private Label lblWinPeModeInfo;
        private Button btnWinPeDiagnostics;
        private Button btnThemeToggle;
        private Button btnLangToggle;
        private Button btnOptions;
        private Panel mainFooterPanel;
        private Label mainFooterIdentity;
        private LinkLabel mainFooterGitHub;
        private LinkLabel mainFooterBlog;
        private LinkLabel mainFooterAffiliation;
        private ToolTip mainFooterToolTip;
        private const string MainFooterGitHubUrl = "https://github.com/AhBiYout-all";
        private const string MainFooterBlogUrl = "https://ahbiyoutvibe.blogspot.com/";
        private const string MainFooterAffiliationUrl = "https://www.cisnet.co.kr";
        private NotifyIcon trayIcon;
        private string mountedIsoPath = null;
        private string mountedIsoDriveLetter = null;
        private string scratchDir = "";
        private bool preventSleep = true;
        private bool debugLog = false;
        private bool autoCleanTemp = true;
        private bool autoDismountIso = false;

        // UI Controls - Tab 1 (Split)
        private TabPage tabSplit;
        private Label lblFile, lblOut, lblSize;
        private Button btnFile, btnOut, btnUsb, btnVerifyHash, btnUsbHelper, btnDevInfo, btnSplitClearLog, btnSplitSaveLog;
        private TextBox txtFile;
        private TextBox txtOut;
        private ComboBox cmbSize;
        private Label lblPreview;
        private CheckBox chkOpenFolder;
        private CheckBox chkGenChecksum;
        private CheckBox chkAutoVerify;
        private CheckBox chkStageLocalSsd;
        private CheckBox chkHighPriority;
        private string lastSummaryPath = "";
        private string lastSummaryInfo = "";
        private Button btnInfo;
        private TextBox txtLog;
        private Button btnStart;
        private Button btnStopSplit;
        private ProgressBar prgSplit;
        private Label lblSplitProgress;

        // UI Controls - Tab 2 (Merge)
        private TabPage tabMerge;
        private Label lblSwm, lblOutWim;
        private Button btnSwm, btnOutWim, btnSendTo, btnExportBat, btnCompareWim, btnMergeClearLog, btnMergeSaveLog;
        private TextBox txtMergeSwm;
        private TextBox txtMergeOutWim;
        private TextBox txtMergeLog;
        private Button btnMergeStart;
        private Button btnStopMerge;
        private ProgressBar prgMerge;
        private Label lblMergeProgress;

        // UI Controls - Tab 3 (Convert & Extract)
        private TabPage tabConvert;
        private Label lblSrc, lblMode, lblIndex, lblIndexHint, lblConvOut;
        private Button btnSrc, btnConvOut, btnWimOptimize, btnDismCleanup, btnBatchQueue, btnConvClearLog, btnConvSaveLog;
        private CheckBox chkBeepOnDone, chkShutdownOnDone;
        private TextBox txtConvSrc;
        private TextBox txtConvOut;
        private ComboBox cmbConvMode;
        private ComboBox cmbConvIndex;
        private Button btnConvReloadIndexes;
        private TextBox txtConvLog;
        private Button btnConvStart;
        private Button btnStopConv;
        private ProgressBar prgConv;
        private Label lblConvProgress;
        private System.Windows.Forms.Timer convImageLoadTimer;
        private int convImageLoadVersion;
        private bool convImageSelectionReady;
        private string loadedConvImagePath;
        private string preferredConvIndex;
        private readonly object localDataLock = new object();
        private LocalData localData;
        private string activeOperationRecordId;
        private string resumedOperationRecordId;
        private string resumedApplySource;
        private string resumedApplyTarget;
        private string resumedApplyIndex;
        private string resumedApplyOptions;

        // UI Controls - Tab 4 (Capture Folder -> WIM)
        private TabPage tabCapture;
        private Label lblCapSrc, lblCapOut, lblCapName, lblCapDescription, lblCapCompress, lblCapProgress, lblCapPreset, lblCapEngine, lblCapThreads, lblCapThreadsInfo, lblCapPurpose, lblCapOsSourceStatus, lblCapOsSources;
        private TextBox txtCapSrc, txtCapOut, txtCapName, txtCapDescription, txtCapLog;
        private ComboBox cmbCapEngine, cmbCapCompress, cmbCapPreset, cmbCapPurpose, cmbCapThreadMode, cmbCapOsSources;
        private NumericUpDown numCapThreads;
        private ToolTip captureThreadToolTip;
        private Button btnCapScanOs;
        private bool captureOsScanRunning, captureOsSourceSelectionUpdating;
        private int captureProcessorCount = 1;
        private string captureProcessorCountError;
        private CheckBox chkCapAppend, chkCapIntegrity, chkCapVerify, chkCapWimScript, chkCapBootable;
        private Button btnCapSrc, btnCapOut, btnCapStart, btnStopCap, btnApplyImg, btnWinPeKit, btnCapEditWimScript, btnCapClearLog, btnCapSaveLog, btnCapPurposeGuide, btnCaptureProfiles;
        private ProgressBar prgCap;

        // UI Controls - Tab 5 (Mount, Driver/Pkg, USB Format, ISO, History)
        private TabPage tabMount;
        private TabPage tabPartitionInit;
        private Label lblMntWim, lblMntIdx, lblMntDir, lblMntProgress;
        private TextBox txtMntWim, txtMntDir, txtMntLog;
        private ComboBox cmbMntIndex;
        private Button btnMntReloadIndexes;
        private Label lblMntIndexStatus;
        private CheckBox chkMntReadOnly;
        private Button btnMntWim, btnMntDir, btnMountImg, btnOpenMntDir, btnMntStatus, btnAddDriver, btnAddPkg, btnUnmountCommit, btnUnmountDiscard;
        private Button btnStopMnt, btnFat32Format, btnMakeIso, btnHistory, btnVhdxTest, btnMntClearLog, btnMntSaveLog;
        private ProgressBar prgMnt;
        private System.Windows.Forms.Timer mntImageLoadTimer;
        private int mntImageLoadVersion;
        private bool mntImageSelectionReady;
        private string loadedMntImagePath;

        // UI Controls - Safe main-tab partition initializer
        private Label lblPartitionInitIntro, lblPartitionInitDisk, lblPartitionInitLayout, lblPartitionInitLog;
        private Label lblPartitionInitSizeNote, lblPartitionInitStatus, lblPartitionInitConfirmPrompt;
        private Label lblPartitionInitStep1, lblPartitionInitStep2, lblPartitionInitStep3, lblPartitionInitStep4, lblPartitionInitStep5;
        private Label lblPartitionInitSystemSize;
        private Label lblPartitionInitTargetNumber;
        private ComboBox cmbPartitionInitDisk, cmbPartitionInitLayout, cmbPartitionInitTargetNumber;
        private NumericUpDown numPartitionInitSize;
        private TextBox txtPartitionInitLog;
        private LinkLabel linkPartitionInitDocs;
        private Button btnPartitionInitRefresh, btnPartitionInitExecute;
        private Button btnPartitionInitReturn;
        private CheckBox chkPartitionInitAllowExternal;
        private bool partitionInitInventoryLoading;
        private Panel partitionInitPanel;
        private bool partitionInitLayoutUpdating;
        private bool partitionInitSelectionSyncing;
        private ApplyReturnState pendingApplyReturn;
        private bool partitionInitReturnAvailable;
        private bool openingApplyFromPartitionInitReturn;

        // Active Process references for Cancel functionality
        private Process currentProcess = null;
        private object processLock = new object();
        private bool isCancelRequested = false;
        private bool isTaskRunning = false;
        private bool highlightLatestCaptureIndexInInfo;
        private Panel headerPanel;
        private Label lblHeader;
        private TabControl tabControl;

        // Animation Spinners
        private System.Windows.Forms.Timer animTimer;
        private int spinnerIndex = 0;
        private readonly string[] spinnerFrames = new string[] { "⠋", "⠙", "⠹", "⠸", "⠼", "⠴", "⠦", "⠧", "⠇", "⠏" };
        private Label activeProgressLabel = null;
        private string activeTaskText = "작업 진행 중";

        // Colors
        private Color lightBg = Color.FromArgb(245, 245, 245);
        private Color lightText = Color.Black;
        private Color darkBg = Color.FromArgb(32, 32, 32);
        private Color darkCard = Color.FromArgb(45, 45, 48);
        private Color darkText = Color.White;

        // UIPI 우회 Win32 WM_DROPFILES 지원 (관리자 권한 실행 시 일반 탐색기에서 드래그 앤 드롭 허용)
        private const int WM_DROPFILES = 0x0233;
        private const uint WM_COPYDATA = 0x004A;
        private const uint WM_COPYGLOBALDATA = 0x0049;
        private const uint MSGFLT_ALLOW = 1;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern void DragAcceptFiles(IntPtr hWnd, bool fAccept);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern uint DragQueryFile(IntPtr hDrop, uint iFile, StringBuilder lpszFile, uint cch);

        [DllImport("shell32.dll")]
        private static extern void DragFinish(IntPtr hDrop);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool ChangeWindowMessageFilterEx(IntPtr hWnd, uint msg, uint action, IntPtr pChangeFilterStruct);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool ChangeWindowMessageFilter(uint msg, uint dwFlag);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern uint SetThreadExecutionState(uint esFlags);
        [DllImport("kernel32.dll")]
        private static extern void GetNativeSystemInfo(out NativeSystemInfo systemInfo);
        private const uint ES_CONTINUOUS = 0x80000000;
        private const uint ES_SYSTEM_REQUIRED = 0x00000001;

        private DropMessageFilter dropFilter;

        private class DropMessageFilter : IMessageFilter
        {
            private MainForm owner;
            public DropMessageFilter(MainForm form) { owner = form; }
            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg == WM_DROPFILES && owner != null && !owner.IsDisposed) {
                    owner.ProcessWmDropFiles(m.WParam);
                    return true;
                }
                return false;
            }
        }

        private void ProcessWmDropFiles(IntPtr hDrop)
        {
            try {
                uint count = DragQueryFile(hDrop, 0xFFFFFFFF, null, 0);
                if (count > 0) {
                    uint len = DragQueryFile(hDrop, 0, null, 0);
                    StringBuilder sb = new StringBuilder((int)len + 1);
                    DragQueryFile(hDrop, 0, sb, len + 1);
                    string droppedPath = sb.ToString();
                    if (!string.IsNullOrEmpty(droppedPath)) {
                        if (isTaskRunning) {
                            MessageBox.Show(T("작업 진행 중에는 파일을 드롭할 수 없습니다.", "Cannot drop files while a task is running."), T("안내", "Info"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                        } else {
                            int curTab = (tabControl != null) ? tabControl.SelectedIndex : 0;
                            HandleDroppedFile(droppedPath, curTab);
                        }
                    }
                }
            } finally {
                DragFinish(hDrop);
            }
        }

        private void RegisterDropForHandle(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return;
            try {
                ChangeWindowMessageFilterEx(hWnd, (uint)WM_DROPFILES, MSGFLT_ALLOW, IntPtr.Zero);
                ChangeWindowMessageFilterEx(hWnd, WM_COPYDATA, MSGFLT_ALLOW, IntPtr.Zero);
                ChangeWindowMessageFilterEx(hWnd, WM_COPYGLOBALDATA, MSGFLT_ALLOW, IntPtr.Zero);
                DragAcceptFiles(hWnd, true);
            } catch { }
        }

        private void RegisterDropRecursive(Control ctrl)
        {
            if (ctrl == null) return;
            if (ctrl.IsHandleCreated) {
                RegisterDropForHandle(ctrl.Handle);
            }
            ctrl.HandleCreated += (s, e) => {
                Control c = s as Control;
                if (c != null && c.IsHandleCreated) RegisterDropForHandle(c.Handle);
            };
            foreach (Control child in ctrl.Controls) {
                RegisterDropRecursive(child);
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try {
                ChangeWindowMessageFilter((uint)WM_DROPFILES, MSGFLT_ALLOW);
                ChangeWindowMessageFilter(WM_COPYDATA, MSGFLT_ALLOW);
                ChangeWindowMessageFilter(WM_COPYGLOBALDATA, MSGFLT_ALLOW);
            } catch { }
            RegisterDropForHandle(this.Handle);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_DROPFILES) {
                ProcessWmDropFiles(m.WParam);
                return;
            }
            base.WndProc(ref m);
        }

        public MainForm() : this(null) { }

        public MainForm(string initialFile)
        {
            this.AutoScaleMode = AutoScaleMode.Dpi;
            this.AutoScaleDimensions = new SizeF(96F, 96F);
            isWinPe = DetectWindowsPe();
            nativeArchitecture = GetNativeArchitectureName();
            isArm64 = string.Equals(nativeArchitecture, "ARM64", StringComparison.OrdinalIgnoreCase);
            this.Text = "AhBi_WimToolkit v" + GetAppVersionString() + (isWinPe ? " WinPE" : " (GUI)");
            this.Size = isWinPe ? new Size(700, 560) : new Size(820, 580);
            if (isWinPe) this.MinimumSize = new Size(640, 500);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MaximizeBox = true;
            this.Font = new Font("맑은 고딕", 9);

            if (File.Exists("app.ico")) {
                try { this.Icon = new Icon("app.ico"); } catch { }
            } else {
                try { this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            }

            // 타이머 설정 (애니메이션 프레임 업데이트)
            animTimer = new System.Windows.Forms.Timer();
            animTimer.Interval = 100;
            animTimer.Tick += AnimTimer_Tick;

            // 상단 헤더 패널 (테마 스위치, 설정, 언어 전환 및 우선순위 옵션 포함)
            headerPanel = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.FromArgb(230, 230, 230) };
            lblHeader = new Label { Location = new Point(10, 10), Size = new Size(205, 23), Text = "AhBi_WimToolkit v" + GetAppVersionString(), Font = new Font("맑은 고딕", 10, FontStyle.Bold) };
            chkHighPriority = new CheckBox { Location = new Point(220, 9), Size = new Size(145, 23), Text = "고속 처리 (우선순위)", Checked = false };
            btnOptions = new Button { Location = new Point(368, 7), Size = new Size(62, 27), Text = "⚙ 설정" };
            btnOptions.Click += BtnOptions_Click;
            btnLangToggle = new Button { Location = new Point(434, 7), Size = new Size(54, 27), Text = "EN" };
            btnLangToggle.Click += (s, e) => ApplyLanguage(currentLang == "ko" ? "en" : "ko");
            btnThemeToggle = new Button { Location = new Point(492, 7), Size = new Size(98, 27), Text = "🌙 다크 모드" };
            btnThemeToggle.Click += (s, e) => ToggleTheme();
            headerPanel.Controls.Add(lblHeader);
            headerPanel.Controls.Add(chkHighPriority);
            headerPanel.Controls.Add(btnOptions);
            headerPanel.Controls.Add(btnLangToggle);
            headerPanel.Controls.Add(btnThemeToggle);
            if (isWinPe) {
                chkHighPriority.Visible = false;
                btnOptions.Visible = false;
                lblHeader.Text = "AhBi_WimToolkit WinPE v" + GetAppVersionString();
                lblHeader.Size = new Size(225, 23);
                btnWinPeDiagnostics = new Button { Location = new Point(250, 7), Size = new Size(112, 27), Text = T("WinPE 진단", "WinPE diagnostics") };
                btnWinPeDiagnostics.Click += (s, e) => ShowWinPeDiagnostics();
                btnWinPeDiagnostics.Visible = false;
                btnLangToggle.Location = new Point(370, 7);
                btnThemeToggle.Location = new Point(430, 7);
                headerPanel.Controls.Add(btnWinPeDiagnostics);
            }

            tabControl = new TabControl {
                Dock = DockStyle.Fill,
                DrawMode = TabDrawMode.OwnerDrawFixed,
                SizeMode = TabSizeMode.Normal,
                Multiline = false
            };
            tabControl.DrawItem += (s, e) => {
                if (e.Index < 0 || e.Index >= tabControl.TabPages.Count) return;
                bool selected = e.Index == tabControl.SelectedIndex;
                bool focused = (e.State & DrawItemState.Focus) == DrawItemState.Focus;
                DrawMainTabItem(e.Graphics, e.Bounds, tabControl.TabPages[e.Index].Text, e.Font,
                    selected, focused, e.Index, isDarkMode, SystemInformation.HighContrast);
            };
            tabSplit = new TabPage("WIM/ESD 이미지 분할");
            tabMerge = new TabPage("SWM ➔ WIM 이미지 병합");
            tabConvert = new TabPage("포맷 변환 & 에디션 추출");
            tabCapture = new TabPage("폴더 ➔ WIM 캡처");
            tabMount = new TabPage("마운트 & 배포 도구");
            tabPartitionInit = new TabPage("파티션 초기화");

            InitializeSplitTab(tabSplit);
            InitializeMergeTab(tabMerge);
            InitializeConvertTab(tabConvert);
            InitializeCaptureTab(tabCapture);
            InitializeMountTab(tabMount);
            InitializePartitionInitializationTab(tabPartitionInit);

            if (isWinPe) {
                tabControl.TabPages.Add(tabCapture);
                tabControl.TabPages.Add(tabPartitionInit);
                if (btnWinPeDiagnostics != null) btnWinPeDiagnostics.Visible = true;
            } else {
                tabControl.TabPages.Add(tabSplit);
                tabControl.TabPages.Add(tabMerge);
                tabControl.TabPages.Add(tabConvert);
                tabControl.TabPages.Add(tabCapture);
                tabControl.TabPages.Add(tabMount);
                tabControl.TabPages.Add(tabPartitionInit);
            }
            tabControl.SelectedIndexChanged += (s, e) => {
                if (tabControl.SelectedTab == tabPartitionInit && cmbPartitionInitDisk.Items.Count == 0)
                    RefreshPartitionInitializationInventory();
            };

            InitializeMainFooter();
            this.Controls.Add(tabControl);
            this.Controls.Add(headerPanel);
            this.Controls.Add(mainFooterPanel);

            // 기본 언어 감지 및 사용자 설정 로드
            string sysLang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ko", StringComparison.OrdinalIgnoreCase) ? "ko" : "en";
            currentLang = sysLang;
            LoadSettings();
            LoadLocalData();
            UpdateCaptureEngineControls();
            if (currentLang != "ko") ApplyLanguage(currentLang);
            ApplyMainFooterLanguage();
            ApplyMainFooterTheme();
            if (isWinPe) ConfigureWinPeMode();
            FitMainWindowToTabs(Screen.FromPoint(Cursor.Position).WorkingArea);
            LayoutMainFooter();
            this.Resize += (s, e) => {
                LayoutMainHeader();
                LayoutMainFooter();
            };

            this.Shown += (s, e) => {
                if (isWinPe) ShowWinPeDiagnostics();
                if (!string.IsNullOrEmpty(initialFile)) {
                    HandleDroppedFile(initialFile, 0);
                }
                if (!isWinPe) CheckForUpdatesAsync();
            };
            trayIcon = new NotifyIcon {
                Icon = this.Icon ?? SystemIcons.Application,
                Text = "AhBi_WimToolkit v" + GetAppVersionString(),
                Visible = false
            };
            trayIcon.DoubleClick += (s, e) => {
                this.Show();
                this.WindowState = FormWindowState.Normal;
                this.Activate();
                trayIcon.Visible = false;
            };
            this.Resize += (s, e) => {
                if (this.WindowState == FormWindowState.Minimized) {
                    trayIcon.Visible = true;
                    this.Hide();
                    trayIcon.ShowBalloonTip(2000, "AhBi_WimToolkit", T("트레이로 최소화되었습니다. 더블 클릭하여 복원하세요.", "Minimized to tray. Double-click to restore."), ToolTipIcon.Info);
                }
            };

            // 모든 하위 컨트롤에 WM_DROPFILES 수용 등록 + 메시지 필터 연결
            RegisterDropRecursive(this);
            dropFilter = new DropMessageFilter(this);
            Application.AddMessageFilter(dropFilter);

            this.FormClosing += (s, e) => {
                if (dropFilter != null) Application.RemoveMessageFilter(dropFilter);
                convImageLoadVersion++;
                mntImageLoadVersion++;
                if (convImageLoadTimer != null) {
                    convImageLoadTimer.Stop();
                    convImageLoadTimer.Dispose();
                }
                if (mntImageLoadTimer != null) {
                    mntImageLoadTimer.Stop();
                    mntImageLoadTimer.Dispose();
                }
                SaveSettings();
                if (trayIcon != null) {
                    trayIcon.Visible = false;
                    trayIcon.Dispose();
                }
                if (mainFooterToolTip != null) mainFooterToolTip.Dispose();
                if (!string.IsNullOrEmpty(mountedIsoPath)) {
                    DismountIso(mountedIsoPath);
                }
                if (autoCleanTemp) {
                    CleanupTempDirs();
                }
            };
        }

        private void FitMainWindowToTabs(Rectangle workingArea)
        {
            int requiredTabWidth = 0;
            foreach (TabPage page in tabControl.TabPages) {
                requiredTabWidth += TextRenderer.MeasureText(page.Text, tabControl.Font).Width + 26;
                ConfigureTabPageLayout(page);
            }

            int nonClientWidth = this.Width - this.ClientSize.Width;
            int minimumPageWidth = 0;
            foreach (TabPage page in tabControl.TabPages) {
                foreach (Control control in page.Controls) {
                    if (control.Dock == DockStyle.None) minimumPageWidth = Math.Max(minimumPageWidth, control.Right + 24);
                }
            }
            int minimumWindowWidth = isWinPe ? 680 : 820;
            int preferredWidth = Math.Max(Math.Max(minimumWindowWidth, requiredTabWidth + nonClientWidth + 16), minimumPageWidth + nonClientWidth);
            int availableWidth = Math.Max(320, workingArea.Width - 24);
            int availableHeight = Math.Max(320, workingArea.Height - 24);
            this.Size = new Size(Math.Min(preferredWidth, availableWidth), Math.Min(isWinPe ? 560 : 580, availableHeight));
            this.MinimumSize = new Size(Math.Min(620, availableWidth), Math.Min(460, availableHeight));
            this.MaximumSize = new Size(availableWidth, availableHeight);
            tabControl.Multiline = true;
            LayoutMainHeader();
        }

        private static void ConfigureTabPageLayout(TabPage page)
        {
            if (page == null) return;
            AdjustWrappedLabels(page);
            int right = 0;
            int bottom = 0;
            foreach (Control control in page.Controls) {
                if (control.Dock != DockStyle.None) continue;
                right = Math.Max(right, control.Right);
                bottom = Math.Max(bottom, control.Bottom);
            }
            page.AutoScroll = true;
            page.AutoScrollMinSize = new Size(right + 16, bottom + 16);
        }

        private void LayoutMainHeader()
        {
            if (headerPanel == null || btnThemeToggle == null) return;
            if (ClientSize.Width < 680) {
                headerPanel.Height = 70;
                lblHeader.Location = new Point(10, 7);
                chkHighPriority.Location = new Point(220, 7);
                btnOptions.Location = new Point(10, 39);
                btnLangToggle.Location = new Point(78, 39);
                btnThemeToggle.Location = new Point(138, 39);
            } else {
                headerPanel.Height = 40;
                lblHeader.Location = new Point(10, 10);
                chkHighPriority.Location = new Point(220, 9);
                btnOptions.Location = new Point(368, 7);
                btnLangToggle.Location = new Point(434, 7);
                btnThemeToggle.Location = new Point(492, 7);
            }
        }

        private void InitializeMainFooter()
        {
            mainFooterPanel = new Panel {
                Dock = DockStyle.Bottom,
                Height = 54,
                BorderStyle = BorderStyle.FixedSingle,
                AccessibleName = T("앱 정보 및 공식 링크", "Application information and official links")
            };
            mainFooterIdentity = new Label {
                Location = new Point(8, 3),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false,
                AccessibleName = T("개발자, 저작권 및 소속회사", "Developer, copyright, and affiliated company")
            };
            mainFooterPanel.Controls.Add(mainFooterIdentity);

            mainFooterToolTip = new ToolTip();
            mainFooterGitHub = CreateMainFooterLink(
                T("GitHub 저장소", "GitHub repository"), MainFooterGitHubUrl);
            mainFooterBlog = CreateMainFooterLink(
                T("공식 Google 블로그", "Official Google blog"), MainFooterBlogUrl);
            mainFooterAffiliation = CreateMainFooterLink(
                T("소속 웹사이트", "Affiliation website"), MainFooterAffiliationUrl);
            mainFooterGitHub.LinkClicked += (s, e) => OpenMainFooterLink(MainFooterGitHubUrl);
            mainFooterBlog.LinkClicked += (s, e) => OpenMainFooterLink(MainFooterBlogUrl);
            mainFooterAffiliation.LinkClicked += (s, e) => OpenMainFooterLink(MainFooterAffiliationUrl);
            mainFooterPanel.Controls.Add(mainFooterGitHub);
            mainFooterPanel.Controls.Add(mainFooterBlog);
            mainFooterPanel.Controls.Add(mainFooterAffiliation);
        }

        private LinkLabel CreateMainFooterLink(string label, string url)
        {
            LinkLabel link = new LinkLabel {
                AutoSize = false,
                Text = label + ": " + url,
                Tag = label,
                TextAlign = ContentAlignment.MiddleLeft,
                TabStop = true,
                UseMnemonic = false,
                LinkBehavior = LinkBehavior.HoverUnderline,
                AccessibleRole = AccessibleRole.Link,
                AccessibleName = label + ": " + url,
                AccessibleDescription = url
            };
            mainFooterToolTip.SetToolTip(link, url);
            return link;
        }

        private void ApplyMainFooterLanguage()
        {
            if (mainFooterIdentity == null || mainFooterGitHub == null) return;
            bool en = currentLang == "en";
            mainFooterIdentity.Text = en
                ? "Developer: AhBiYout  |  Copyright: AhBiYout  |  Company: (주)청운정보시스템"
                : "개발자: AhBiYout  |  저작권: AhBiYout  |  소속회사: (주)청운정보시스템";
            SetMainFooterLanguage(mainFooterGitHub, en ? "GitHub repository" : "GitHub 저장소", MainFooterGitHubUrl);
            SetMainFooterLanguage(mainFooterBlog, en ? "Official Google Blog" : "공식 Google 블로그", MainFooterBlogUrl);
            SetMainFooterLanguage(mainFooterAffiliation, en ? "Affiliation" : "소속", MainFooterAffiliationUrl);
            mainFooterPanel.AccessibleName = en
                ? "Application information and official links"
                : "앱 정보 및 공식 링크";
            mainFooterIdentity.AccessibleName = en
                ? "Developer, copyright, and affiliated company"
                : "개발자, 저작권 및 소속회사";
            LayoutMainFooter();
        }

        private static void SetMainFooterLanguage(LinkLabel link, string label, string url)
        {
            link.Tag = label;
            link.Text = label + ": " + url;
            link.AccessibleName = label + ": " + url;
            link.AccessibleDescription = url;
        }

        private void ApplyMainFooterTheme()
        {
            if (mainFooterPanel == null) return;
            bool highContrast = SystemInformation.HighContrast;
            mainFooterPanel.BackColor = highContrast
                ? SystemColors.Control
                : (isDarkMode ? darkBg : lightBg);
            mainFooterPanel.ForeColor = highContrast
                ? SystemColors.ControlText
                : (isDarkMode ? darkText : lightText);
            if (mainFooterIdentity != null) mainFooterIdentity.ForeColor = mainFooterPanel.ForeColor;
            Color linkColor = highContrast
                ? SystemColors.HotTrack
                : (isDarkMode ? Color.LightSkyBlue : Color.Blue);
            foreach (LinkLabel link in new[] { mainFooterGitHub, mainFooterBlog, mainFooterAffiliation }) {
                if (link == null) continue;
                link.LinkColor = linkColor;
                link.ActiveLinkColor = highContrast ? SystemColors.Highlight : (isDarkMode ? Color.LightCyan : Color.DarkBlue);
                link.VisitedLinkColor = highContrast ? SystemColors.HotTrack : (isDarkMode ? Color.Plum : Color.Purple);
            }
        }

        private void OpenMainFooterLink(string url)
        {
            if (url != MainFooterGitHubUrl && url != MainFooterBlogUrl && url != MainFooterAffiliationUrl) {
                MessageBox.Show(T("허용되지 않은 링크입니다.", "This link is not allowed."),
                    "AhBi_WimToolkit", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            try {
                Uri target = new Uri(url, UriKind.Absolute);
                if (target.Scheme != Uri.UriSchemeHttps) throw new InvalidOperationException("Only HTTPS links are allowed.");
                Process.Start(new ProcessStartInfo { FileName = target.AbsoluteUri, UseShellExecute = true });
            } catch (Exception ex) {
                MessageBox.Show(string.Format(T("링크를 열 수 없습니다. 주소를 복사해 브라우저에서 열어 주세요.\r\n{0}\r\n\r\n오류: {1}",
                    "Could not open the link. Copy the address and open it in a browser.\r\n{0}\r\n\r\nError: {1}"), url, ex.Message),
                    T("링크 열기 오류", "Unable to open link"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static void LayoutMainFooter(Panel footer, Label identity, params LinkLabel[] links)
        {
            if (footer == null || identity == null || links == null) return;
            int horizontalPadding = 8;
            int availableWidth = Math.Max(1, footer.ClientSize.Width - horizontalPadding * 2);
            identity.Location = new Point(horizontalPadding, 3);
            Size identitySize = TextRenderer.MeasureText(identity.Text, identity.Font,
                new Size(availableWidth, 1000), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            int identityHeight = Math.Max(18, identitySize.Height);
            identity.Size = new Size(availableWidth, identityHeight);

            int rowHeight = 22;
            int y = identity.Bottom + 1;
            int x = horizontalPadding;
            foreach (LinkLabel link in links) {
                if (link == null || !link.Visible) continue;
                string url = link.AccessibleDescription ?? "";
                string label = Convert.ToString(link.Tag, CultureInfo.InvariantCulture);
                string labeledText = string.IsNullOrEmpty(label) ? url : label + ": " + url;
                int labeledWidth = TextRenderer.MeasureText(labeledText, link.Font).Width + 8;
                link.Text = labeledWidth > availableWidth ? url : labeledText;
                int linkWidth = Math.Max(1, TextRenderer.MeasureText(link.Text, link.Font).Width + 8);
                linkWidth = Math.Min(availableWidth, linkWidth);
                if (x > horizontalPadding && x + linkWidth > footer.ClientSize.Width - horizontalPadding) {
                    x = horizontalPadding;
                    y += rowHeight;
                }
                link.SetBounds(x, y, linkWidth, rowHeight);
                x += linkWidth + 14;
            }
            footer.Height = y + rowHeight + 5;
        }

        private void LayoutMainFooter()
        {
            LayoutMainFooter(mainFooterPanel, mainFooterIdentity,
                mainFooterGitHub, mainFooterBlog, mainFooterAffiliation);
        }

        private void AnimTimer_Tick(object sender, EventArgs e)
        {
            spinnerIndex = (spinnerIndex + 1) % spinnerFrames.Length;
            if (activeProgressLabel != null && activeProgressLabel.Visible && !activeProgressLabel.Text.Contains("%"))
            {
                activeProgressLabel.Text = string.Format("{0} {1} 처리 중... (잠시만 기다려주세요)", spinnerFrames[spinnerIndex], activeTaskText);
            }
        }

        private void StartAnimation(ProgressBar prg, Label lbl, string taskName)
        {
            activeTaskText = taskName;
            activeProgressLabel = lbl;
            lbl.Text = string.Format("⠋ {0} 처리 중... (잠시만 기다려주세요)", taskName);
            lbl.Visible = true;
            prg.Visible = true;
            prg.Style = ProgressBarStyle.Marquee;
            prg.MarqueeAnimationSpeed = 30;
            animTimer.Start();
        }

        private void StopAnimation(ProgressBar prg, Label lbl)
        {
            animTimer.Stop();
            prg.Visible = false;
            lbl.Visible = false;
            activeProgressLabel = null;
        }

        private void InitializeSplitTab(TabPage tab)
        {
            // 1. WIM / ESD 파일 선택
            lblFile = new Label { Location = new Point(15, 18), Size = new Size(95, 23), Text = "WIM/ESD 파일:" };
            txtFile = new TextBox { Location = new Point(115, 16), Size = new Size(250, 23), Text = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "install.wim") };
            txtFile.TextChanged += (s, e) => UpdatePreview();

            btnFile = new Button { Location = new Point(372, 14), Size = new Size(90, 27), Text = "찾아보기..." };
            btnFile.Click += (s, e) => {
                OpenFileDialog dlg = new OpenFileDialog { Filter = "WIM/ESD/ISO 파일 (*.wim;*.esd;*.iso)|*.wim;*.esd;*.iso|모든 파일 (*.*)|*.*" };
                if (dlg.ShowDialog() == DialogResult.OK) {
                    if (Path.GetExtension(dlg.FileName).Equals(".iso", StringComparison.OrdinalIgnoreCase)) {
                        HandleDroppedFile(dlg.FileName, 0);
                    } else {
                        txtFile.Text = dlg.FileName;
                        txtOut.Text = Path.GetDirectoryName(dlg.FileName);
                    }
                }
            };

            btnInfo = new Button { Location = new Point(468, 14), Size = new Size(110, 27), Text = "WIM 정보 보기" };
            btnInfo.Click += BtnWimInfo_Click;

            tab.Controls.Add(lblFile); tab.Controls.Add(txtFile); tab.Controls.Add(btnFile); tab.Controls.Add(btnInfo);

            // 2. 출력 폴더 선택 & USB 감지
            lblOut = new Label { Location = new Point(15, 53), Size = new Size(95, 23), Text = "출력 폴더:" };
            txtOut = new TextBox { Location = new Point(115, 51), Size = new Size(250, 23), Text = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\') };
            btnOut = new Button { Location = new Point(372, 49), Size = new Size(90, 27), Text = "찾아보기..." };
            btnOut.Click += (s, e) => {
                FolderBrowserDialog dlg = new FolderBrowserDialog { Description = "분할된 .swm 파일이 저장될 폴더를 선택하세요." };
                if (Directory.Exists(txtOut.Text)) dlg.SelectedPath = txtOut.Text;
                if (dlg.ShowDialog() == DialogResult.OK) {
                    txtOut.Text = dlg.SelectedPath;
                }
            };

            btnUsb = new Button { Location = new Point(468, 49), Size = new Size(110, 27), Text = "USB 자동 감지" };
            btnUsb.Click += BtnUsb_Click;

            tab.Controls.Add(lblOut); tab.Controls.Add(txtOut); tab.Controls.Add(btnOut); tab.Controls.Add(btnUsb);

            // 3. 용량 설정 & 예상 개수
            lblSize = new Label { Location = new Point(15, 88), Size = new Size(95, 23), Text = "분할 크기(MB):" };
            cmbSize = new ComboBox { Location = new Point(115, 86), Size = new Size(140, 23) };
            cmbSize.Items.AddRange(new object[] { "4000 (FAT32 표준)", "3800 (안전값)", "2000", "1000" });
            cmbSize.SelectedIndex = 0;
            cmbSize.TextChanged += (s, e) => UpdatePreview();
            cmbSize.SelectedIndexChanged += (s, e) => UpdatePreview();

            lblPreview = new Label { Location = new Point(265, 88), Size = new Size(310, 23), Text = "예상 분할 파일: - 개", ForeColor = Color.Blue };

            tab.Controls.Add(lblSize); tab.Controls.Add(cmbSize); tab.Controls.Add(lblPreview);

            // 4. 옵션
            chkOpenFolder = new CheckBox { Location = new Point(15, 118), Size = new Size(140, 23), Text = "완료 후 폴더 열기", Checked = true };
            chkGenChecksum = new CheckBox { Location = new Point(160, 118), Size = new Size(140, 23), Text = "SHA-256 해시 생성", Checked = true };
            chkAutoVerify = new CheckBox { Location = new Point(305, 118), Size = new Size(135, 23), Text = "생성 후 자동 검증", Checked = false };
            chkStageLocalSsd = new CheckBox { Location = new Point(445, 118), Size = new Size(145, 23), Text = "USB 로컬 스테이징", Checked = false };
            tab.Controls.Add(chkOpenFolder); tab.Controls.Add(chkGenChecksum); tab.Controls.Add(chkAutoVerify); tab.Controls.Add(chkStageLocalSsd);

            // 5. 진행 애니메이션 바 & 상태 라벨
            lblSplitProgress = new Label { Location = new Point(15, 145), Size = new Size(563, 20), Text = "작업 진행 중...", ForeColor = Color.DarkBlue, Visible = false, Font = new Font("맑은 고딕", 9, FontStyle.Bold) };
            prgSplit = new ProgressBar { Location = new Point(15, 168), Size = new Size(563, 18), Visible = false };
            tab.Controls.Add(lblSplitProgress); tab.Controls.Add(prgSplit);

            // 6. 진행 로그 창 & 로그 제어 버튼
            txtLog = new TextBox { Location = new Point(15, 192), Size = new Size(563, 150), Multiline = true, ScrollBars = ScrollBars.Vertical, ReadOnly = true, Text = "파일 및 출력 경로를 설정한 후 [분할 시작]을 누르세요. (드래그 & 드롭 지원)\r\n" };
            btnSplitClearLog = new Button { Location = new Point(410, 348), Size = new Size(80, 24), Text = "로그 지우기" };
            btnSplitSaveLog = new Button { Location = new Point(496, 348), Size = new Size(82, 24), Text = "로그 저장" };
            btnSplitClearLog.Click += (s, e) => txtLog.Clear();
            btnSplitSaveLog.Click += (s, e) => SaveLogToFile(txtLog, "split");
            tab.Controls.Add(txtLog); tab.Controls.Add(btnSplitClearLog); tab.Controls.Add(btnSplitSaveLog);

            // 7. 실행 버튼, 중지 버튼, 해시 검증, USB 보조 & 제작자 정보 버튼
            btnStart = new Button { Location = new Point(15, 380), Size = new Size(115, 40), Text = "분할 시작", BackColor = Color.LightSkyBlue };
            btnStopSplit = new Button { Location = new Point(136, 380), Size = new Size(115, 40), Text = "⛔ 작업 중지", BackColor = Color.LightCoral, Enabled = false };
            btnVerifyHash = new Button { Location = new Point(257, 380), Size = new Size(103, 40), Text = "해시 검증" };
            btnUsbHelper = new Button { Location = new Point(366, 380), Size = new Size(103, 40), Text = "USB 보조" };
            btnDevInfo = new Button { Location = new Point(475, 380), Size = new Size(103, 40), Text = "제작자 정보" };
            btnVerifyHash.Click += BtnVerifyHash_Click;
            btnUsbHelper.Click += BtnUsbHelper_Click;
            btnDevInfo.Click += ShowDevInfo;

            btnStart.Click += StartSplit;
            btnStopSplit.Click += (s, e) => CancelCurrentProcess(txtLog);

            tab.Controls.Add(btnStart); tab.Controls.Add(btnStopSplit); tab.Controls.Add(btnVerifyHash); tab.Controls.Add(btnUsbHelper); tab.Controls.Add(btnDevInfo);

            UpdatePreview();
        }

        private void InitializeMergeTab(TabPage tab)
        {
            lblSwm = new Label { Location = new Point(15, 20), Size = new Size(110, 23), Text = "첫번째 SWM 파일:" };
            txtMergeSwm = new TextBox { Location = new Point(130, 18), Size = new Size(330, 23), Text = "" };

            btnSwm = new Button { Location = new Point(468, 16), Size = new Size(110, 27), Text = "찾아보기..." };
            btnSwm.Click += (s, e) => {
                OpenFileDialog dlg = new OpenFileDialog { Filter = "SWM 분할 파일 (*.swm)|*.swm|모든 파일 (*.*)|*.*" };
                if (dlg.ShowDialog() == DialogResult.OK) {
                    SetMergePathsFromSwm(dlg.FileName);
                }
            };
            tab.Controls.Add(lblSwm); tab.Controls.Add(txtMergeSwm); tab.Controls.Add(btnSwm);

            lblOutWim = new Label { Location = new Point(15, 60), Size = new Size(110, 23), Text = "생성될 WIM 경로:" };
            txtMergeOutWim = new TextBox { Location = new Point(130, 58), Size = new Size(330, 23), Text = "" };
            btnOutWim = new Button { Location = new Point(468, 56), Size = new Size(110, 27), Text = "찾아보기..." };
            btnOutWim.Click += (s, e) => {
                SaveFileDialog dlg = new SaveFileDialog { Filter = "WIM 파일 (*.wim)|*.wim", DefaultExt = "wim" };
                if (dlg.ShowDialog() == DialogResult.OK) {
                    txtMergeOutWim.Text = dlg.FileName;
                }
            };
            tab.Controls.Add(lblOutWim); tab.Controls.Add(txtMergeOutWim); tab.Controls.Add(btnOutWim);

            lblMergeProgress = new Label { Location = new Point(15, 95), Size = new Size(563, 20), Text = "작업 진행 중...", ForeColor = Color.DarkGreen, Visible = false, Font = new Font("맑은 고딕", 9, FontStyle.Bold) };
            prgMerge = new ProgressBar { Location = new Point(15, 118), Size = new Size(563, 18), Visible = false };
            tab.Controls.Add(lblMergeProgress); tab.Controls.Add(prgMerge);

            txtMergeLog = new TextBox { Location = new Point(15, 142), Size = new Size(563, 200), Multiline = true, ScrollBars = ScrollBars.Vertical, ReadOnly = true, Text = "분할된 .swm 파일(예: install.swm 또는 install1.swm)을 선택 후 [병합 시작]을 누르세요.\r\n" };
            btnMergeClearLog = new Button { Location = new Point(410, 348), Size = new Size(80, 24), Text = "로그 지우기" };
            btnMergeSaveLog = new Button { Location = new Point(496, 348), Size = new Size(82, 24), Text = "로그 저장" };
            btnMergeClearLog.Click += (s, e) => txtMergeLog.Clear();
            btnMergeSaveLog.Click += (s, e) => SaveLogToFile(txtMergeLog, "merge");
            tab.Controls.Add(txtMergeLog); tab.Controls.Add(btnMergeClearLog); tab.Controls.Add(btnMergeSaveLog);

            btnMergeStart = new Button { Location = new Point(15, 380), Size = new Size(105, 40), Text = "병합 시작", BackColor = Color.LightGreen };
            btnStopMerge = new Button { Location = new Point(125, 380), Size = new Size(100, 40), Text = "⛔ 작업 중지", BackColor = Color.LightCoral, Enabled = false };
            btnSendTo = new Button { Location = new Point(230, 380), Size = new Size(115, 40), Text = "SendTo 등록" };
            btnExportBat = new Button { Location = new Point(350, 380), Size = new Size(115, 40), Text = "배치 내보내기" };
            btnCompareWim = new Button { Location = new Point(470, 380), Size = new Size(108, 40), Text = "이미지 비교" };
            btnMergeStart.Click += StartMerge;
            btnStopMerge.Click += (s, e) => CancelCurrentProcess(txtMergeLog);
            btnSendTo.Click += BtnSendTo_Click;
            btnExportBat.Click += BtnExportBat_Click;
            btnCompareWim.Click += BtnCompareWim_Click;

            tab.Controls.Add(btnMergeStart); tab.Controls.Add(btnStopMerge); tab.Controls.Add(btnSendTo); tab.Controls.Add(btnExportBat); tab.Controls.Add(btnCompareWim);

        }

        private void InitializeConvertTab(TabPage tab)
        {
            lblSrc = new Label { Location = new Point(15, 20), Size = new Size(110, 23), Text = "원본 이미지 파일:" };
            txtConvSrc = new TextBox { Location = new Point(130, 18), Size = new Size(330, 23), Text = "" };

            btnSrc = new Button { Location = new Point(468, 16), Size = new Size(110, 27), Text = "찾아보기..." };
            btnSrc.Click += (s, e) => {
                OpenFileDialog dlg = new OpenFileDialog { Filter = "WIM/ESD 파일 (*.wim;*.esd)|*.wim;*.esd|모든 파일 (*.*)|*.*" };
                if (dlg.ShowDialog() == DialogResult.OK) {
                    txtConvSrc.Text = dlg.FileName;
                    AutoSetConvertOutPath(dlg.FileName);
                }
            };
            tab.Controls.Add(lblSrc); tab.Controls.Add(txtConvSrc); tab.Controls.Add(btnSrc);

            lblMode = new Label { Location = new Point(15, 58), Size = new Size(110, 23), Text = "작업 모드:" };
            cmbConvMode = new ComboBox { Location = new Point(130, 56), Size = new Size(200, 23), DropDownStyle = ComboBoxStyle.DropDownList };
            cmbConvMode.Items.AddRange(new object[] { "WIM ➔ ESD (고압축)", "ESD ➔ WIM (편집용)", "특정 Index 에디션 추출" });
            cmbConvMode.SelectedIndex = 0;
            cmbConvMode.SelectedIndexChanged += (s, e) => {
                if (!string.IsNullOrEmpty(txtConvSrc.Text)) AutoSetConvertOutPath(txtConvSrc.Text);
            };

            lblIndex = new Label { Location = new Point(15, 90), Size = new Size(110, 23), Text = "이미지 Index:" };
            cmbConvIndex = new ComboBox { Location = new Point(130, 88), Size = new Size(400, 23), DropDownStyle = ComboBoxStyle.DropDownList, Enabled = false };
            btnConvReloadIndexes = new Button { Location = new Point(535, 86), Size = new Size(43, 27), Text = "조회", Enabled = false };
            lblIndexHint = new Label { Location = new Point(130, 114), Size = new Size(448, 18), Text = T("원본을 선택하면 Index 목록을 조회합니다. 단일 Index 또는 전체(all)를 선택하세요.", "Select a source to load indexes, then choose one Index or all."), ForeColor = Color.Gray };

            btnConvReloadIndexes.Click += (s, e) => BeginConvertImageIndexLoad();
            cmbConvIndex.SelectedIndexChanged += (s, e) => UpdateConvertStartEnabled();
            convImageLoadTimer = new System.Windows.Forms.Timer { Interval = 450 };
            convImageLoadTimer.Tick += (s, e) => {
                convImageLoadTimer.Stop();
                BeginConvertImageIndexLoad();
            };
            txtConvSrc.TextChanged += (s, e) => ScheduleConvertImageIndexLoad();

            tab.Controls.Add(lblMode); tab.Controls.Add(cmbConvMode);
            tab.Controls.Add(lblIndex); tab.Controls.Add(cmbConvIndex); tab.Controls.Add(btnConvReloadIndexes); tab.Controls.Add(lblIndexHint);

            lblConvOut = new Label { Location = new Point(15, 142), Size = new Size(110, 23), Text = "출력 파일 경로:" };
            txtConvOut = new TextBox { Location = new Point(130, 140), Size = new Size(330, 23), Text = "" };
            btnConvOut = new Button { Location = new Point(468, 138), Size = new Size(110, 27), Text = "찾아보기..." };
            btnConvOut.Click += (s, e) => {
                SaveFileDialog dlg = new SaveFileDialog { Filter = "이미지 파일 (*.wim;*.esd)|*.wim;*.esd" };
                if (dlg.ShowDialog() == DialogResult.OK) {
                    txtConvOut.Text = dlg.FileName;
                }
            };
            tab.Controls.Add(lblConvOut); tab.Controls.Add(txtConvOut); tab.Controls.Add(btnConvOut);

            chkBeepOnDone = new CheckBox { Location = new Point(130, 168), Size = new Size(140, 22), Text = "작업 완료 시 알림음", Checked = false };
            chkShutdownOnDone = new CheckBox { Location = new Point(280, 168), Size = new Size(180, 22), Text = "작업 완료 후 PC 자동 종료", Checked = false };
            tab.Controls.Add(chkBeepOnDone); tab.Controls.Add(chkShutdownOnDone);

            lblConvProgress = new Label { Location = new Point(15, 190), Size = new Size(563, 20), Text = "작업 진행 중...", ForeColor = Color.DarkOrange, Visible = false, Font = new Font("맑은 고딕", 9, FontStyle.Bold) };
            prgConv = new ProgressBar { Location = new Point(15, 213), Size = new Size(563, 18), Visible = false };
            tab.Controls.Add(lblConvProgress); tab.Controls.Add(prgConv);

            txtConvLog = new TextBox { Location = new Point(15, 237), Size = new Size(563, 130), Multiline = true, ScrollBars = ScrollBars.Vertical, ReadOnly = true, Text = "원본 WIM/ESD 이미지 선택 후 변환 또는 추출을 진행하세요.\r\n" };
            btnConvClearLog = new Button { Location = new Point(410, 371), Size = new Size(80, 24), Text = "로그 지우기" };
            btnConvSaveLog = new Button { Location = new Point(496, 371), Size = new Size(82, 24), Text = "로그 저장" };
            btnConvClearLog.Click += (s, e) => txtConvLog.Clear();
            btnConvSaveLog.Click += (s, e) => SaveLogToFile(txtConvLog, "convert");
            tab.Controls.Add(txtConvLog); tab.Controls.Add(btnConvClearLog); tab.Controls.Add(btnConvSaveLog);

            btnConvStart = new Button { Location = new Point(15, 402), Size = new Size(110, 40), Text = "변환/추출 시작", BackColor = Color.Orange, Enabled = false };
            btnStopConv = new Button { Location = new Point(130, 402), Size = new Size(100, 40), Text = "⛔ 작업 중지", BackColor = Color.LightCoral, Enabled = false };
            btnWimOptimize = new Button { Location = new Point(235, 402), Size = new Size(110, 40), Text = "WIM 다이어트" };
            btnDismCleanup = new Button { Location = new Point(350, 402), Size = new Size(115, 40), Text = "DISM 마운트 정리" };
            btnBatchQueue = new Button { Location = new Point(470, 402), Size = new Size(108, 40), Text = "일괄 대기열" };
            btnConvStart.Click += StartConvert;
            btnStopConv.Click += (s, e) => CancelCurrentProcess(txtConvLog);
            btnWimOptimize.Click += BtnWimOptimize_Click;
            btnDismCleanup.Click += BtnDismCleanup_Click;
            btnBatchQueue.Click += BtnBatchQueue_Click;

            tab.Controls.Add(btnConvStart); tab.Controls.Add(btnStopConv); tab.Controls.Add(btnWimOptimize); tab.Controls.Add(btnDismCleanup); tab.Controls.Add(btnBatchQueue);

        }

        private void InitializeCaptureTab(TabPage tab)
        {
            DetectCaptureProcessorCount();
            lblCapSrc = new Label { Location = new Point(15, 20), Size = new Size(110, 23), Text = "캡처할 폴더:" };
            txtCapSrc = new TextBox { Location = new Point(130, 18), Size = new Size(225, 23), Text = "" };
            btnCapSrc = new Button { Location = new Point(360, 16), Size = new Size(105, 27), Text = "찾아보기..." };
            btnCapSrc.Click += (s, e) => {
                FolderBrowserDialog dlg = new FolderBrowserDialog { Description = "WIM 이미지로 캡처할 원본 폴더를 선택하세요." };
                if (Directory.Exists(txtCapSrc.Text)) dlg.SelectedPath = txtCapSrc.Text;
                if (dlg.ShowDialog() == DialogResult.OK) {
                    txtCapSrc.Text = dlg.SelectedPath;
                    if (string.IsNullOrEmpty(txtCapOut.Text)) {
                        string folderName = Path.GetFileName(dlg.SelectedPath.TrimEnd('\\'));
                        if (string.IsNullOrEmpty(folderName)) folderName = "CapturedDrive";
                        txtCapOut.Text = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, folderName + ".wim");
                    }
                }
            };
            btnCapScanOs = new Button {
                Location = new Point(470, 16), Size = new Size(108, 27),
                Text = T("OS 찾기/갱신", "Scan OS volumes"),
                AccessibleName = T("Windows OS 원본 볼륨 검색", "Scan for Windows OS source volumes")
            };
            btnCapScanOs.Click += (s, e) => ScanCaptureOsSources();
            tab.Controls.Add(lblCapSrc); tab.Controls.Add(txtCapSrc); tab.Controls.Add(btnCapSrc); tab.Controls.Add(btnCapScanOs);

            lblCapOsSources = new Label { Location = new Point(15, 50), Size = new Size(110, 23), Text = T("Windows 원본:", "Windows sources:") };
            cmbCapOsSources = new ComboBox {
                Location = new Point(130, 48), Size = new Size(448, 24),
                DropDownStyle = ComboBoxStyle.DropDownList, DropDownWidth = 680, FormattingEnabled = true,
                AccessibleName = T("검색된 Windows 설치 원본 볼륨", "Discovered Windows installation source volumes")
            };
            cmbCapOsSources.Format += (s, e) => {
                CaptureOsSourceChoice choice = e.ListItem as CaptureOsSourceChoice;
                if (choice != null) e.Value = choice.GetDisplayString(currentLang == "en");
            };
            lblCapOsSourceStatus = new Label {
                Location = new Point(130, 74), Size = new Size(448, 32),
                AutoSize = false, AutoEllipsis = false, ForeColor = Color.Gray,
                Text = T("검색은 읽기 전용입니다. 원본 경로는 목록에서 직접 선택한 후에만 설정됩니다.",
                    "Scanning is read-only. The source path is set only after you explicitly select a listed volume.")
            };
            cmbCapOsSources.SelectedIndexChanged += (s, e) => ApplySelectedCaptureOsSource();
            txtCapSrc.TextChanged += (s, e) => {
                if (!captureOsSourceSelectionUpdating && cmbCapOsSources != null && cmbCapOsSources.SelectedIndex >= 0)
                    cmbCapOsSources.SelectedIndex = -1;
            };
            tab.Controls.Add(lblCapOsSources); tab.Controls.Add(cmbCapOsSources); tab.Controls.Add(lblCapOsSourceStatus);

            lblCapOut = new Label { Location = new Point(15, 110), Size = new Size(110, 23), Text = "생성될 WIM 경로:" };
            txtCapOut = new TextBox { Location = new Point(130, 108), Size = new Size(330, 23), Text = "" };
            btnCapOut = new Button { Location = new Point(468, 106), Size = new Size(110, 27), Text = "찾아보기..." };
            btnCapOut.Click += (s, e) => {
                SaveFileDialog dlg = new SaveFileDialog { Filter = "WIM 파일 (*.wim)|*.wim", DefaultExt = "wim" };
                if (dlg.ShowDialog() == DialogResult.OK) txtCapOut.Text = dlg.FileName;
            };
            tab.Controls.Add(lblCapOut); tab.Controls.Add(txtCapOut); tab.Controls.Add(btnCapOut);

            lblCapEngine = new Label { Location = new Point(15, 148), Size = new Size(80, 23), Text = "캡처 엔진:" };
            cmbCapEngine = new ComboBox { Location = new Point(97, 146), Size = new Size(150, 23), DropDownStyle = ComboBoxStyle.DropDownList };
            cmbCapEngine.Items.AddRange(new object[] { "DISM (Windows)", "wimlib (멀티스레드)" });
            cmbCapEngine.SelectedIndex = 0;
            lblCapThreads = new Label { Location = new Point(253, 148), Size = new Size(94, 23), Text = "압축 스레드:" };
            cmbCapThreadMode = new ComboBox {
                Location = new Point(348, 146),
                Size = new Size(91, 23),
                DropDownStyle = ComboBoxStyle.DropDownList,
                AccessibleName = T("압축 스레드 모드", "Compression thread mode")
            };
            cmbCapThreadMode.Items.AddRange(new object[] {
                T(string.Format("자동 ({0})", captureProcessorCount), string.Format("Auto ({0})", captureProcessorCount)),
                T("수동", "Manual")
            });
            cmbCapThreadMode.SelectedIndex = 0;
            numCapThreads = new NumericUpDown {
                Location = new Point(443, 146),
                Size = new Size(52, 23),
                Minimum = 1,
                Maximum = 256,
                Value = Math.Max(1, Math.Min(256, captureProcessorCount))
            };
            lblCapThreadsInfo = new Label {
                Location = new Point(499, 148),
                Size = new Size(82, 23),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            captureThreadToolTip = new ToolTip();
            cmbCapThreadMode.SelectedIndexChanged += (s, e) => UpdateCaptureThreadControls();
            numCapThreads.ValueChanged += (s, e) => UpdateCaptureThreadControls();
            cmbCapPurpose = new ComboBox { Location = new Point(477, 204), Size = new Size(104, 23), DropDownStyle = ComboBoxStyle.DropDownList };
            lblCapPurpose = new Label { Location = new Point(421, 206), Size = new Size(54, 23), Text = T("용도:", "Purpose:") };
            cmbCapPurpose.Items.AddRange(new object[] { T("배포용", "Deployment"), T("백업용", "Backup") });
            cmbCapPurpose.SelectedIndex = 1;
            cmbCapEngine.SelectedIndexChanged += (s, e) => UpdateCaptureEngineControls();
            tab.Controls.Add(lblCapEngine); tab.Controls.Add(cmbCapEngine); tab.Controls.Add(lblCapThreads); tab.Controls.Add(cmbCapThreadMode); tab.Controls.Add(numCapThreads); tab.Controls.Add(lblCapThreadsInfo);
            tab.Controls.Add(lblCapPurpose); tab.Controls.Add(cmbCapPurpose);
            UpdateCaptureThreadControls();

            lblCapName = new Label { Location = new Point(15, 178), Size = new Size(75, 23), Text = "이미지 이름:" };
            txtCapName = new TextBox {
                Location = new Point(92, 176),
                Size = new Size(145, 23),
                Text = "CapturedImage",
                MaxLength = 255,
                AccessibleName = T("이미지 이름", "Image name"),
                AccessibleDescription = T("새 WIM Index에 기록할 이름입니다. 비워 두면 CapturedImage를 사용합니다.",
                    "Name recorded for the new WIM index. Blank uses CapturedImage.")
            };
            lblCapCompress = new Label { Location = new Point(244, 178), Size = new Size(65, 23), Text = "압축 방식:" };
            cmbCapCompress = new ComboBox { Location = new Point(312, 176), Size = new Size(140, 23), DropDownStyle = ComboBoxStyle.DropDownList };
            cmbCapCompress.Items.AddRange(new object[] { "max (고압축)", "fast (표준)", "none (무압축)" });
            cmbCapCompress.SelectedIndex = 0;
            chkCapBootable = new CheckBox { Location = new Point(458, 177), Size = new Size(132, 22), Text = "/Bootable 플래그", Checked = false };
            tab.Controls.Add(lblCapName); tab.Controls.Add(txtCapName); tab.Controls.Add(lblCapCompress); tab.Controls.Add(cmbCapCompress); tab.Controls.Add(chkCapBootable);

            lblCapDescription = new Label { Location = new Point(15, 206), Size = new Size(75, 23), Text = "이미지 설명:" };
            txtCapDescription = new TextBox {
                Location = new Point(92, 204),
                Size = new Size(320, 23),
                MaxLength = 1024,
                AccessibleName = T("이미지 설명", "Image description"),
                AccessibleDescription = T("새 WIM Index의 선택적 설명입니다. 비워 두면 설명 없이 캡처합니다.",
                    "Optional description for the new WIM index. Leave blank to capture without a description.")
            };
            tab.Controls.Add(lblCapDescription); tab.Controls.Add(txtCapDescription);

            chkCapAppend = new CheckBox { Location = new Point(15, 232), Size = new Size(125, 22), Text = "기존 WIM에 추가", Checked = false };
            chkCapIntegrity = new CheckBox { Location = new Point(143, 232), Size = new Size(132, 22), Text = "무결성(/CheckIntegrity)", Checked = true };
            chkCapVerify = new CheckBox { Location = new Point(278, 232), Size = new Size(102, 22), Text = "캡처 후 검증", Checked = false };
            chkCapWimScript = new CheckBox { Location = new Point(383, 232), Size = new Size(124, 22), Text = "wimscript.ini 제외", Checked = true };
            btnCapEditWimScript = new Button { Location = new Point(510, 230), Size = new Size(68, 24), Text = "제외 편집" };
            btnCapEditWimScript.Click += BtnEditWimScript_Click;
            chkCapAppend.CheckedChanged += (s, e) => UpdateCaptureEngineControls();
            tab.Controls.Add(chkCapAppend); tab.Controls.Add(chkCapIntegrity); tab.Controls.Add(chkCapVerify); tab.Controls.Add(chkCapWimScript); tab.Controls.Add(btnCapEditWimScript);

            lblCapProgress = new Label { Location = new Point(15, 258), Size = new Size(563, 20), Text = "작업 진행 중...", ForeColor = Color.Purple, Visible = false, Font = new Font("맑은 고딕", 9, FontStyle.Bold) };
            prgCap = new ProgressBar { Location = new Point(15, 278), Size = new Size(563, 18), Visible = false };
            tab.Controls.Add(lblCapProgress); tab.Controls.Add(prgCap);

            txtCapLog = new TextBox { Location = new Point(15, 300), Size = new Size(563, 106), Multiline = true, ScrollBars = ScrollBars.Vertical, ReadOnly = true, Text = "원본 폴더와 저장할 WIM 경로를 지정한 후 [캡처 시작]을 누르세요.\r\n" };
            lblCapPreset = new Label { Location = new Point(15, 412), Size = new Size(55, 22), Text = "프리셋:" };
            cmbCapPreset = new ComboBox { Location = new Point(72, 410), Size = new Size(165, 23), DropDownStyle = ComboBoxStyle.DropDownList };
            cmbCapPreset.Items.AddRange(new object[] {
                "사용자 지정",
                "빠른 백업 (fast + 제외목록)",
                "배포용 고압축 (max + 무결성 + 제외)",
                "초고속 무압축 (none)"
            });
            cmbCapPreset.SelectedIndex = 0;
            cmbCapPreset.SelectedIndexChanged += (s, e) => {
                if (cmbCapPreset.SelectedIndex == 1) {
                    cmbCapCompress.SelectedIndex = 1;
                    chkCapIntegrity.Checked = false;
                    chkCapVerify.Checked = false;
                    chkCapWimScript.Checked = true;
                } else if (cmbCapPreset.SelectedIndex == 2) {
                    cmbCapCompress.SelectedIndex = 0;
                    chkCapIntegrity.Checked = true;
                    chkCapVerify.Checked = false;
                    chkCapWimScript.Checked = true;
                } else if (cmbCapPreset.SelectedIndex == 3) {
                    cmbCapCompress.SelectedIndex = 2;
                    chkCapIntegrity.Checked = false;
                    chkCapVerify.Checked = false;
                }
            };
            btnCapPurposeGuide = new Button { Location = new Point(314, 410), Size = new Size(90, 24), Text = T("용도 안내", "Purpose guide") };
            btnCapPurposeGuide.Click += (s, e) => ShowCapturePurposeGuidance();
            btnCaptureProfiles = new Button { Location = new Point(242, 410), Size = new Size(68, 24), Text = T("프로필", "Profiles") };
            btnCaptureProfiles.Click += (s, e) => ShowCaptureProfiles();
            btnCapClearLog = new Button { Location = new Point(410, 410), Size = new Size(80, 24), Text = "로그 지우기" };
            btnCapSaveLog = new Button { Location = new Point(496, 410), Size = new Size(82, 24), Text = "로그 저장" };
            btnCapClearLog.Click += (s, e) => txtCapLog.Clear();
            btnCapSaveLog.Click += (s, e) => SaveLogToFile(txtCapLog, "capture");
            tab.Controls.Add(txtCapLog); tab.Controls.Add(lblCapPreset); tab.Controls.Add(cmbCapPreset); tab.Controls.Add(btnCaptureProfiles); tab.Controls.Add(btnCapPurposeGuide); tab.Controls.Add(btnCapClearLog); tab.Controls.Add(btnCapSaveLog);

            btnCapStart = new Button { Location = new Point(15, 442), Size = new Size(125, 40), Text = "캡처 시작", BackColor = Color.Plum };
            btnStopCap = new Button { Location = new Point(146, 442), Size = new Size(125, 40), Text = "⛔ 작업 중지", BackColor = Color.LightCoral, Enabled = false };
            btnApplyImg = new Button { Location = new Point(277, 442), Size = new Size(145, 40), Text = "WIM 적용 (/Apply)" };
            btnWinPeKit = new Button { Location = new Point(428, 442), Size = new Size(150, 40), Text = "WinPE 배치 키트" };
            btnCapStart.Click += StartCapture;
            btnStopCap.Click += (s, e) => CancelCurrentProcess(txtCapLog);
            btnApplyImg.Click += BtnApplyImg_Click;
            btnWinPeKit.Click += BtnWinPeKit_Click;
            tab.Controls.Add(btnCapStart); tab.Controls.Add(btnStopCap); tab.Controls.Add(btnApplyImg); tab.Controls.Add(btnWinPeKit);

            if (isWinPe) {
                lblWinPeModeInfo = new Label {
                    Location = new Point(15, 492),
                    Size = new Size(563, 40),
                    Text = T("WinPE 모드: 캡처·WIM 적용·파티션 도우미만 표시합니다.",
                        "WinPE mode: only Capture, WIM Apply, and partition helper are shown."),
                    ForeColor = Color.DarkOrange,
                    AutoEllipsis = true
                };
                tab.Controls.Add(lblWinPeModeInfo);
            }
        }

        private static string GetCaptureWindowsInstallationState(bool isAccessible, bool hasWindowsDirectory,
            bool hasSystem32Directory, bool hasWinSxSDirectory, bool hasSystemHiveMarker, bool isCurrentWindows)
        {
            if (!isAccessible) return "Unknown";
            bool complete = hasWindowsDirectory && hasSystem32Directory && hasWinSxSDirectory && hasSystemHiveMarker;
            bool partial = hasWindowsDirectory || hasSystem32Directory || hasWinSxSDirectory || hasSystemHiveMarker;
            if (complete) return isCurrentWindows ? "Current Windows" : "Offline Windows";
            return partial ? "Unknown (partial OS markers)" : "Unknown (no OS markers)";
        }

        private static string GetCaptureOsSourceBlockReason(CaptureOsSourceChoice source)
        {
            if (source == null) return "Source volume information is missing.";
            if (!string.IsNullOrEmpty(source.QueryError)) return "Storage partition/disk identity query failed: " + source.QueryError;
            if (!source.IsAccessible) return "Volume root is inaccessible.";
            if (source.IsEfiPartition) return "EFI System partitions are not Windows image sources.";
            if (source.IsRecoveryPartition || string.Equals(source.PartitionType, "Recovery", StringComparison.OrdinalIgnoreCase))
                return "Recovery partitions are excluded.";
            if (!string.Equals(source.InstallationState, "Current Windows", StringComparison.OrdinalIgnoreCase) &&
                (source.IsSystemDisk || source.IsBootDisk))
                return "This volume is on a system/boot disk and is not the current Windows installation.";
            string driveType = (source.DriveType ?? "").Trim();
            if (string.Equals(driveType, "Removable", StringComparison.OrdinalIgnoreCase))
                return "Removable media is excluded from OS-volume sources.";
            if (string.Equals(driveType, "Network", StringComparison.OrdinalIgnoreCase))
                return "Network volumes are excluded from OS-volume sources.";
            if (!string.Equals(driveType, "Fixed", StringComparison.OrdinalIgnoreCase))
                return "Only local fixed volumes are supported; drive type is unknown or unsupported.";
            if (!string.Equals(source.InstallationState, "Current Windows", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(source.InstallationState, "Offline Windows", StringComparison.OrdinalIgnoreCase))
                return "Complete Windows installation markers were not found; source is ambiguous.";
            if (source.IsOfflineDisk) return "The disk is offline.";
            return null;
        }

        private static string GetCaptureOsSourceBlockReasonText(string reason, bool english)
        {
            if (english || string.IsNullOrEmpty(reason)) return reason ?? "";
            switch (reason) {
                case "Volume root is inaccessible.": return "볼륨 루트에 접근할 수 없습니다.";
                case "EFI System partitions are not Windows image sources.": return "EFI 시스템 파티션은 Windows 이미지 원본이 아닙니다.";
                case "Recovery partitions are excluded.": return "복구 파티션은 제외됩니다.";
                case "Removable media is excluded from OS-volume sources.": return "이동식 미디어는 OS 볼륨 원본에서 제외됩니다.";
                case "Network volumes are excluded from OS-volume sources.": return "네트워크 볼륨은 OS 볼륨 원본에서 제외됩니다.";
                case "Only local fixed volumes are supported; drive type is unknown or unsupported.": return "로컬 고정 볼륨만 지원합니다. 드라이브 유형이 알 수 없거나 지원되지 않습니다.";
                case "Complete Windows installation markers were not found; source is ambiguous.": return "완전한 Windows 설치 표식을 찾지 못해 원본이 불명확합니다.";
                case "The disk is offline.": return "디스크가 오프라인입니다.";
                case "This volume is on a system/boot disk and is not the current Windows installation.": return "현재 Windows 설치가 아닌 시스템/부팅 디스크의 볼륨입니다.";
                default:
                    return reason.StartsWith("Storage partition/disk identity query failed:", StringComparison.Ordinal)
                        ? "Storage 파티션/디스크 식별 조회 실패: " + reason.Substring("Storage partition/disk identity query failed:".Length).Trim()
                        : reason;
            }
        }

        private static bool IsCaptureSourceOnActiveWindowsVolume(string sourceDirectory, string windowsDirectory, string systemDirectory)
        {
            try {
                string sourceRoot = Path.GetPathRoot(Path.GetFullPath(sourceDirectory));
                string windowsRoot = Path.GetPathRoot(Path.GetFullPath(windowsDirectory));
                string systemRoot = Path.GetPathRoot(Path.GetFullPath(systemDirectory));
                return !string.IsNullOrWhiteSpace(sourceRoot) &&
                    (string.Equals(sourceRoot, windowsRoot, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(sourceRoot, systemRoot, StringComparison.OrdinalIgnoreCase));
            } catch { return false; }
        }

        private List<CaptureOsSourceChoice> GetCaptureOsSourceChoices()
        {
            string script =
                "$ErrorActionPreference = 'Stop'; " +
                "foreach ($name in @('Get-Volume','Get-Partition','Get-Disk')) { if (-not (Get-Command $name -ErrorAction SilentlyContinue)) { throw ('Required Storage cmdlet is unavailable: ' + $name) } }; " +
                "$volumes = @(Get-Volume -ErrorAction Stop | Where-Object { $_.DriveLetter } | Sort-Object DriveLetter); " +
                "foreach ($v in $volumes) { $letter = ([string]$v.DriveLetter).TrimEnd(':'); $diskNo = -1; $partNo = -1; $partType = ''; $bus = ''; $isSystem = $false; $isBoot = $false; $offline = $false; $isEfi = $false; $isRecovery = $false; $queryError = ''; " +
                "try { $p = Get-Partition -DriveLetter $letter -ErrorAction Stop | Select-Object -First 1; if (-not $p) { throw 'No partition maps to this drive letter.' }; " +
                "$d = Get-Disk -Number $p.DiskNumber -ErrorAction Stop; $diskNo = [int]$d.Number; $partNo = [int]$p.PartitionNumber; $partType = [string]$p.Type; $bus = [string]$d.BusType; " +
                "$isSystem = [bool]$d.IsSystem -or [bool]$p.IsSystem; $isBoot = [bool]$d.IsBoot -or [bool]$p.IsBoot; $offline = [bool]$d.IsOffline; " +
                "$gptType = ([string]$p.GptType).Trim().Trim('{','}'); $isEfi = $gptType -eq 'c12a7328-f81f-11d2-ba4b-00a0c93ec93b' -or $partType -eq 'System'; " +
                "$isRecovery = $gptType -eq 'de94bba4-06d1-4d40-a16a-bfd50179d6ac' -or $partType -eq 'Recovery' } catch { $queryError = $_.Exception.Message }; " +
                "$encode = { param($value) [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes([string]$value)) }; " +
                "'{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}|{8}|{9}|{10}|{11}|{12}|{13}' -f $letter, (& $encode $v.FileSystemLabel), (& $encode $v.FileSystem), (& $encode $v.DriveType), $diskNo, $partNo, (& $encode $partType), (& $encode $bus), $isSystem, $isBoot, $offline, $isEfi, $isRecovery, (& $encode $queryError) }";
            ProcessStartInfo psi = new ProcessStartInfo {
                FileName = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell\\v1.0\\powershell.exe"),
                Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " +
                    Convert.ToBase64String(Encoding.Unicode.GetBytes(script)),
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.Default, StandardErrorEncoding = Encoding.Default, CreateNoWindow = true
            };
            string output, error;
            int exitCode = RunProcessAndCapture(psi, out output, out error);
            if (exitCode != 0) throw new InvalidOperationException(string.IsNullOrWhiteSpace(error)
                ? "PowerShell/Storage volume scan failed." : error.Trim());
            List<CaptureOsSourceChoice> choices = new List<CaptureOsSourceChoice>();
            string currentWindowsRoot = Path.GetPathRoot(Environment.SystemDirectory);
            foreach (string line in (output ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) {
                string[] fields = line.Split('|');
                int diskNumber, partitionNumber;
                if (fields.Length != 14 || !int.TryParse(fields[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out diskNumber) ||
                    !int.TryParse(fields[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out partitionNumber))
                    throw new InvalidOperationException("Unexpected Windows source-volume inventory output.");
                Func<int, bool> parseBool = index => {
                    bool value;
                    if (!bool.TryParse(fields[index], out value)) throw new InvalidOperationException("Invalid Windows source-volume state.");
                    return value;
                };
                Func<int, string> decode = index => string.IsNullOrEmpty(fields[index])
                    ? "" : new UTF8Encoding(false, true).GetString(Convert.FromBase64String(fields[index]));
                string root = fields[0] + ":\\";
                bool accessible = false;
                bool hasWindows = false, hasSystem32 = false, hasWinSxS = false, hasSystemHive = false;
                try {
                    accessible = Directory.Exists(root);
                    if (accessible) {
                        hasWindows = Directory.Exists(Path.Combine(root, "Windows"));
                        hasSystem32 = Directory.Exists(Path.Combine(root, "Windows", "System32"));
                        hasWinSxS = Directory.Exists(Path.Combine(root, "Windows", "WinSxS"));
                        hasSystemHive = File.Exists(Path.Combine(root, "Windows", "System32", "Config", "SYSTEM"));
                    }
                } catch { accessible = false; }
                bool current = string.Equals(Path.GetPathRoot(root), currentWindowsRoot, StringComparison.OrdinalIgnoreCase);
                CaptureOsSourceChoice source = new CaptureOsSourceChoice {
                    RootPath = root, VolumeLabel = decode(1), FileSystem = decode(2), DriveType = decode(3),
                    DiskNumber = diskNumber, PartitionNumber = partitionNumber, PartitionType = decode(6), BusType = decode(7),
                    IsSystemDisk = parseBool(8), IsBootDisk = parseBool(9), IsOfflineDisk = parseBool(10),
                    IsEfiPartition = parseBool(11), IsRecoveryPartition = parseBool(12), QueryError = decode(13),
                    IsAccessible = accessible, HasWindowsDirectory = hasWindows, HasSystem32Directory = hasSystem32,
                    HasWinSxSDirectory = hasWinSxS, HasSystemHiveMarker = hasSystemHive, IsCurrentWindows = current
                };
                source.InstallationState = GetCaptureWindowsInstallationState(accessible, hasWindows, hasSystem32, hasWinSxS, hasSystemHive, current);
                source.BlockReason = GetCaptureOsSourceBlockReason(source);
                choices.Add(source);
            }
            return choices;
        }

        private void ScanCaptureOsSources()
        {
            if (captureOsScanRunning) return;
            captureOsScanRunning = true;
            btnCapScanOs.Enabled = false;
            cmbCapOsSources.Items.Clear();
            lblCapOsSourceStatus.Text = T("Windows/Storage 볼륨을 읽기 전용으로 조회 중입니다...",
                "Scanning Windows/Storage volumes read-only...");
            ThreadPool.QueueUserWorkItem(state => {
                List<CaptureOsSourceChoice> choices = null;
                string failure = null;
                try { choices = GetCaptureOsSourceChoices(); } catch (Exception ex) { failure = ex.Message; }
                SafeUiInvoke(() => {
                    captureOsScanRunning = false;
                    btnCapScanOs.Enabled = true;
                    cmbCapOsSources.Items.Clear();
                    if (failure != null) {
                        lblCapOsSourceStatus.Text = T("Windows OS 볼륨 조회를 사용할 수 없습니다. PowerShell/Storage 구성요소를 확인하세요: ",
                            "Windows OS volume scan is unavailable. Check PowerShell/Storage components: ") + failure;
                        SetCaptureOsSourceStatusAppearance(true);
                        return;
                    }
                    foreach (CaptureOsSourceChoice choice in choices) cmbCapOsSources.Items.Add(choice);
                    if (choices.Count == 0) {
                        lblCapOsSourceStatus.Text = T("Windows Storage에서 드라이브 문자 볼륨을 찾지 못했습니다. 수동 폴더 찾아보기를 사용할 수 있습니다.",
                            "Windows Storage returned no drive-letter volumes. Manual folder browsing remains available.");
                    } else {
                        lblCapOsSourceStatus.Text = string.Format(T("{0}개 볼륨을 확인했습니다. OS 표식과 차단 사유를 검토하고 선택하세요. 자동 선택은 하지 않습니다.",
                            "{0} volumes inspected. Review OS markers and any blocking reason, then select explicitly. Nothing is auto-selected."), choices.Count);
                    }
                    SetCaptureOsSourceStatusAppearance(false);
                });
            });
        }

        private void ApplySelectedCaptureOsSource()
        {
            CaptureOsSourceChoice selected = cmbCapOsSources == null ? null : cmbCapOsSources.SelectedItem as CaptureOsSourceChoice;
            if (selected == null) return;
            if (!selected.IsEligible) {
                lblCapOsSourceStatus.Text = selected.GetDisplayString(currentLang == "en");
                SetCaptureOsSourceStatusAppearance(true);
                return;
            }
            captureOsSourceSelectionUpdating = true;
            try { txtCapSrc.Text = selected.RootPath; }
            finally { captureOsSourceSelectionUpdating = false; }
            lblCapOsSourceStatus.Text = selected.GetDisplayString(currentLang == "en") +
                (selected.IsCurrentWindows ? T(" · 실행 중인 Windows 볼륨입니다. 캡처 시작 시 별도 위험 확인이 필요합니다.",
                    " · This is the live Windows volume; a separate warning/confirmation is required before capture.") : "");
            SetCaptureOsSourceStatusAppearance(selected.IsCurrentWindows);
        }

        private void SetCaptureOsSourceStatusAppearance(bool warning)
        {
            if (lblCapOsSourceStatus == null) return;
            lblCapOsSourceStatus.ForeColor = warning ? Color.DarkOrange : (isDarkMode ? Color.Silver : Color.Gray);
            lblCapOsSourceStatus.AccessibleDescription = lblCapOsSourceStatus.Text;
            if (captureThreadToolTip != null)
                captureThreadToolTip.SetToolTip(lblCapOsSourceStatus, lblCapOsSourceStatus.Text);
        }

        private void DetectCaptureProcessorCount()
        {
            try {
                captureProcessorCount = Environment.ProcessorCount;
                if (captureProcessorCount < 1) {
                    throw new InvalidOperationException("Environment.ProcessorCount returned an invalid value.");
                }
            } catch (Exception ex) {
                captureProcessorCount = 1;
                captureProcessorCountError = ex.Message;
            }
        }

        private static int ResolveCaptureThreadCount(int processorCount, int manualThreads, bool automatic)
        {
            if (automatic) return Math.Max(1, Math.Min(256, processorCount));
            return Math.Max(1, Math.Min(256, manualThreads));
        }

        private void UpdateCaptureThreadControls()
        {
            if (cmbCapThreadMode == null || numCapThreads == null || lblCapThreadsInfo == null) return;
            bool useWimlib = cmbCapEngine != null && cmbCapEngine.SelectedIndex == 1;
            bool automatic = cmbCapThreadMode.SelectedIndex != 1;
            int applied = ResolveCaptureThreadCount(captureProcessorCountError == null ? captureProcessorCount : 0,
                (int)numCapThreads.Value, automatic);
            numCapThreads.Enabled = useWimlib && !automatic;
            cmbCapThreadMode.Enabled = useWimlib;
            lblCapThreads.Enabled = useWimlib;
            if (!useWimlib) {
                lblCapThreadsInfo.Text = "DISM";
                lblCapThreadsInfo.ForeColor = isDarkMode ? Color.Silver : Color.Gray;
                lblCapThreadsInfo.AccessibleDescription = T(
                    "DISM 캡처에는 이 앱이 설정하는 압축 스레드 옵션이 없습니다. DISM 자체가 작업 스레드를 관리합니다.",
                    "DISM capture has no compression-thread option set by this app; DISM manages its own worker threads.");
            } else if (captureProcessorCountError != null) {
                lblCapThreadsInfo.Text = string.Format("CPU ? / {0}*", applied);
                lblCapThreadsInfo.ForeColor = Color.DarkOrange;
                lblCapThreadsInfo.AccessibleDescription = T(
                    (automatic ? "CPU 수 감지 실패. 자동 모드는 안전한 기본값 1 스레드를 사용합니다. " : "CPU 수 감지 실패. 수동으로 지정한 스레드 수를 사용합니다. ") + captureProcessorCountError,
                    (automatic ? "CPU count detection failed. Auto mode uses the safe fallback of 1 thread. " : "CPU count detection failed. The manual thread count is used. ") + captureProcessorCountError);
            } else {
                lblCapThreadsInfo.Text = string.Format("CPU {0} / {1}", captureProcessorCount, applied);
                lblCapThreadsInfo.ForeColor = isDarkMode ? Color.Silver : Color.Gray;
                lblCapThreadsInfo.AccessibleDescription = T(
                    string.Format("감지된 논리 CPU {0}개, 실제 적용 스레드 {1}개입니다. 자동 모드는 최대 256 스레드로 제한됩니다.",
                        captureProcessorCount, applied),
                    string.Format("{0} logical CPUs detected; {1} threads will be applied. Automatic mode is capped at 256 threads.",
                        captureProcessorCount, applied));
            }
            string threadHelp = T(
                "자동은 감지된 논리 CPU 수를 사용합니다(최대 256). 수동은 지정한 스레드 수를 사용합니다. DISM에는 앱의 스레드 설정이 전달되지 않습니다.",
                "Auto uses the detected logical CPU count (maximum 256). Manual uses the selected thread count. This setting is not passed to DISM.");
            if (captureProcessorCountError != null) threadHelp += " " + captureProcessorCountError;
            captureThreadToolTip.SetToolTip(cmbCapThreadMode, threadHelp);
            captureThreadToolTip.SetToolTip(numCapThreads, threadHelp);
            captureThreadToolTip.SetToolTip(lblCapThreadsInfo, lblCapThreadsInfo.AccessibleDescription);
        }

        private void UpdateCaptureEngineControls()
        {
            if (cmbCapEngine == null) return;
            if (isWinPe && isArm64 && cmbCapEngine.SelectedIndex != 0) cmbCapEngine.SelectedIndex = 0;
            bool useWimlib = cmbCapEngine.SelectedIndex == 1;
            bool isAppend = chkCapAppend != null && chkCapAppend.Checked;
            if (isWinPe && isArm64) cmbCapEngine.Enabled = false;
            UpdateCaptureThreadControls();
            if (cmbCapCompress != null) cmbCapCompress.Enabled = !isAppend;
            if (chkCapBootable != null) chkCapBootable.Enabled = !isAppend;
            if (isWinPe && lblWinPeModeInfo != null) {
                if (isArm64) {
                    lblWinPeModeInfo.Text = T("ARM64 WinPE: wimlib 실행 파일이 없어 DISM만 지원합니다. DISM을 직접 선택해 사용하세요.",
                        "ARM64 WinPE: no wimlib binary is packaged; only DISM is supported. Select DISM explicitly.");
                } else if (useWimlib) {
                    List<string> missing = GetMissingWimlibRuntimeFiles(AppDomain.CurrentDomain.BaseDirectory, IntPtr.Size == 8);
                    lblWinPeModeInfo.Text = missing.Count == 0
                        ? T("WinPE 모드 · wimlib 기본 선택됨 · 엔진/DLL 확인됨 · 캡처 전 사전 검사를 실행합니다.",
                            "WinPE mode · wimlib selected by default · engine/DLL present · capture preflight runs before start.")
                        : T("WinPE 모드 · wimlib 기본 선택됨 · 필수 파일 누락: 진단을 확인하고 DISM을 직접 선택하세요.",
                            "WinPE mode · wimlib selected by default · required files missing: review diagnostics and explicitly select DISM.");
                } else {
                    lblWinPeModeInfo.Text = T("WinPE 모드 · DISM을 명시적으로 선택했습니다. wimlib 누락 시 자동 전환하지 않습니다.",
                        "WinPE mode · DISM is explicitly selected. Missing wimlib never triggers an automatic engine switch.");
                }
            }
        }

        private void ConfigureWinPeMode()
        {
            if (!isWinPe) return;
            cmbCapEngine.SelectedIndex = isArm64 ? 0 : 1;
            chkHighPriority.Visible = false;
            btnOptions.Visible = false;
            if (btnWinPeKit != null) btnWinPeKit.Visible = false;
            if (btnCaptureProfiles != null) btnCaptureProfiles.Visible = false;
            UpdateCaptureEngineControls();
        }

        private void InitializeMountTab(TabPage tab)
        {
            lblMntWim = new Label { Location = new Point(15, 18), Size = new Size(100, 23), Text = "대상 WIM 파일:" };
            txtMntWim = new TextBox { Location = new Point(120, 16), Size = new Size(340, 23), Text = "" };
            btnMntWim = new Button { Location = new Point(468, 14), Size = new Size(110, 27), Text = "찾아보기..." };
            btnMntWim.Click += (s, e) => {
                OpenFileDialog dlg = new OpenFileDialog { Filter = "WIM 파일 (*.wim)|*.wim|모든 파일 (*.*)|*.*" };
                if (dlg.ShowDialog() == DialogResult.OK) txtMntWim.Text = dlg.FileName;
            };
            tab.Controls.Add(lblMntWim); tab.Controls.Add(txtMntWim); tab.Controls.Add(btnMntWim);

            lblMntIdx = new Label { Location = new Point(15, 54), Size = new Size(58, 23), Text = "Index:" };
            cmbMntIndex = new ComboBox { Location = new Point(76, 52), Size = new Size(350, 23), DropDownStyle = ComboBoxStyle.DropDownList, Enabled = false };
            btnMntReloadIndexes = new Button { Location = new Point(431, 50), Size = new Size(55, 27), Text = "조회", Enabled = false };
            lblMntIndexStatus = new Label { Location = new Point(76, 78), Size = new Size(410, 18), Text = T("원본을 선택하면 Index 목록을 조회합니다.", "Select a source to load image indexes."), ForeColor = Color.Gray };
            chkMntReadOnly = new CheckBox { Location = new Point(493, 53), Size = new Size(90, 23), Text = "읽기 전용", Checked = false };
            btnMntStatus = new Button { Location = new Point(493, 78), Size = new Size(90, 25), Text = T("마운트 조회", "Mount status") };

            lblMntDir = new Label { Location = new Point(15, 104), Size = new Size(100, 23), Text = "마운트 폴더:" };
            txtMntDir = new TextBox { Location = new Point(120, 102), Size = new Size(290, 23), Text = Path.Combine(Path.GetTempPath(), "WimSplitter_Mount") };
            btnMntDir = new Button { Location = new Point(415, 100), Size = new Size(45, 27), Text = "..." };
            btnMntDir.Click += (s, e) => {
                FolderBrowserDialog dlg = new FolderBrowserDialog { Description = "WIM을 마운트할 빈 폴더를 선택하세요." };
                if (Directory.Exists(txtMntDir.Text)) dlg.SelectedPath = txtMntDir.Text;
                if (dlg.ShowDialog() == DialogResult.OK) txtMntDir.Text = dlg.SelectedPath;
            };
            tab.Controls.Add(lblMntIdx); tab.Controls.Add(cmbMntIndex); tab.Controls.Add(btnMntReloadIndexes);
            tab.Controls.Add(lblMntIndexStatus); tab.Controls.Add(btnMntStatus); tab.Controls.Add(lblMntDir);
            tab.Controls.Add(txtMntDir); tab.Controls.Add(btnMntDir); tab.Controls.Add(chkMntReadOnly);

            btnMountImg = new Button { Location = new Point(15, 134), Size = new Size(78, 30), Text = "마운트", BackColor = Color.LightSkyBlue, Enabled = false };
            btnOpenMntDir = new Button { Location = new Point(97, 134), Size = new Size(82, 30), Text = "폴더 열기" };
            btnAddDriver = new Button { Location = new Point(183, 134), Size = new Size(96, 30), Text = "드라이버 주입" };
            btnAddPkg = new Button { Location = new Point(283, 134), Size = new Size(96, 30), Text = "패키지 주입" };
            btnUnmountCommit = new Button { Location = new Point(383, 134), Size = new Size(98, 30), Text = "저장 언마운트", BackColor = Color.LightGreen };
            btnUnmountDiscard = new Button { Location = new Point(485, 134), Size = new Size(93, 30), Text = "폐기 언마운트", BackColor = Color.Khaki };

            btnMntReloadIndexes.Click += (s, e) => BeginMountImageIndexLoad();
            cmbMntIndex.SelectedIndexChanged += (s, e) => UpdateMountEnabled();
            mntImageLoadTimer = new System.Windows.Forms.Timer { Interval = 450 };
            mntImageLoadTimer.Tick += (s, e) => {
                mntImageLoadTimer.Stop();
                BeginMountImageIndexLoad();
            };
            txtMntWim.TextChanged += (s, e) => ScheduleMountImageIndexLoad();
            btnMountImg.Click += BtnMountImg_Click;
            btnOpenMntDir.Click += (s, e) => { if (Directory.Exists(txtMntDir.Text)) Process.Start("explorer.exe", txtMntDir.Text); };
            btnAddDriver.Click += BtnAddDriver_Click;
            btnAddPkg.Click += BtnAddPkg_Click;
            btnUnmountCommit.Click += (s, e) => UnmountWimImage(true);
            btnUnmountDiscard.Click += (s, e) => UnmountWimImage(false);

            tab.Controls.Add(btnMountImg); tab.Controls.Add(btnOpenMntDir); tab.Controls.Add(btnAddDriver);
            tab.Controls.Add(btnAddPkg); tab.Controls.Add(btnUnmountCommit); tab.Controls.Add(btnUnmountDiscard);

            lblMntProgress = new Label { Location = new Point(15, 170), Size = new Size(563, 20), Text = "작업 진행 중...", ForeColor = Color.Teal, Visible = false, Font = new Font("맑은 고딕", 9, FontStyle.Bold) };
            prgMnt = new ProgressBar { Location = new Point(15, 192), Size = new Size(563, 18), Visible = false };
            tab.Controls.Add(lblMntProgress); tab.Controls.Add(prgMnt);

            txtMntLog = new TextBox { Location = new Point(15, 216), Size = new Size(563, 126), Multiline = true, ScrollBars = ScrollBars.Vertical, ReadOnly = true, Text = "WIM 마운트 후 드라이버/패키지 주입, USB FAT32 포맷, 부팅 ISO 생성, 작업 이력 조회를 사용할 수 있습니다.\r\n" };
            btnMntClearLog = new Button { Location = new Point(410, 348), Size = new Size(80, 24), Text = "로그 지우기" };
            btnMntSaveLog = new Button { Location = new Point(496, 348), Size = new Size(82, 24), Text = "로그 저장" };
            btnMntClearLog.Click += (s, e) => txtMntLog.Clear();
            btnMntSaveLog.Click += (s, e) => SaveLogToFile(txtMntLog, "mount");
            tab.Controls.Add(txtMntLog); tab.Controls.Add(btnMntClearLog); tab.Controls.Add(btnMntSaveLog);

            btnStopMnt = new Button { Location = new Point(15, 380), Size = new Size(100, 40), Text = "⛔ 작업 중지", BackColor = Color.LightCoral, Enabled = false };
            btnFat32Format = new Button { Location = new Point(120, 380), Size = new Size(108, 40), Text = "USB FAT32 포맷" };
            btnMakeIso = new Button { Location = new Point(233, 380), Size = new Size(108, 40), Text = "부팅 ISO 생성" };
            btnVhdxTest = new Button { Location = new Point(346, 380), Size = new Size(108, 40), Text = T("VHDX 안전 테스트", "Safe VHDX test") };
            btnHistory = new Button { Location = new Point(459, 380), Size = new Size(119, 40), Text = "작업 이력 보기" };

            btnMntStatus.Click += (s, e) => RefreshMountedWimStatus();
            btnStopMnt.Click += (s, e) => CancelCurrentProcess(txtMntLog);
            btnFat32Format.Click += BtnFat32Format_Click;
            btnMakeIso.Click += BtnMakeIso_Click;
            btnVhdxTest.Click += (s, e) => StartSafeVhdxTest();
            btnHistory.Click += BtnHistory_Click;

            tab.Controls.Add(btnStopMnt); tab.Controls.Add(btnFat32Format); tab.Controls.Add(btnMakeIso); tab.Controls.Add(btnVhdxTest); tab.Controls.Add(btnHistory);

        }

        private void InitializePartitionInitializationTab(TabPage tab)
        {
            partitionInitPanel = new Panel {
                Location = new Point(0, 0), Size = new Size(600, 650),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            lblPartitionInitIntro = new Label {
                Location = new Point(15, 10), Size = new Size(540, 40), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = false, AutoSize = false,
                Text = T("주의: 기존 파티션이 제거되어 데이터에 접근할 수 없게 됩니다. 보안 삭제는 아닙니다.",
                    "Warning: Existing partitions will be removed and data may become inaccessible. This is not a secure erase.")
            };
            lblPartitionInitStep1 = new Label { AutoSize = false, Text = T("1. 대상 디스크 선택", "1. Select target disk"), Font = new Font(Font, FontStyle.Bold) };
            lblPartitionInitStep2 = new Label {
                AutoSize = false, Visible = true,
                Text = T("2. 외장 디스크 허용 (선택)", "2. External disk opt-in"),
                Font = new Font(Font, FontStyle.Bold)
            };
            lblPartitionInitStep3 = new Label { AutoSize = false, Text = T("3. 파티션 구성 선택", "3. Choose partition layout"), Font = new Font(Font, FontStyle.Bold) };
            lblPartitionInitStep4 = new Label { AutoSize = false, Text = T("4. 확인 후 초기화", "4. Confirm and initialize"), Font = new Font(Font, FontStyle.Bold) };
            lblPartitionInitStep5 = new Label { AutoSize = false, Text = T("5. 결과 및 로그", "5. Result and log"), Font = new Font(Font, FontStyle.Bold) };
            lblPartitionInitStep1.AccessibleName = lblPartitionInitStep1.Text;
            lblPartitionInitStep2.AccessibleName = lblPartitionInitStep2.Text;
            lblPartitionInitStep3.AccessibleName = lblPartitionInitStep3.Text;
            lblPartitionInitStep4.AccessibleName = lblPartitionInitStep4.Text;
            lblPartitionInitStep5.AccessibleName = lblPartitionInitStep5.Text;
            lblPartitionInitDisk = new Label { Location = new Point(15, 58), Size = new Size(65, 24), Text = T("디스크:", "Disk:") };
            cmbPartitionInitDisk = new ComboBox {
                Location = new Point(82, 56), Size = new Size(365, 26), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                DropDownStyle = ComboBoxStyle.DropDownList, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 42,
                DropDownWidth = 560, AccessibleName = T("초기화할 물리 디스크", "Physical disk to initialize")
            };
            btnPartitionInitRefresh = new Button { Location = new Point(455, 55), Size = new Size(100, 28), Anchor = AnchorStyles.Top | AnchorStyles.Right, Text = T("새로고침", "Refresh") };
            lblPartitionInitStatus = new Label {
                Location = new Point(15, 88), Size = new Size(540, 56), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = false, AutoSize = false, BorderStyle = BorderStyle.FixedSingle,
                Text = T("새로고침 후 디스크를 선택하세요. 차단 사유는 선택 상세에 표시됩니다.",
                    "Refresh and select a disk. Blocking reasons appear in its details.")
            };
            chkPartitionInitAllowExternal = new CheckBox {
                Location = new Point(15, 150), Size = new Size(540, 38),
                Visible = true,
                Enabled = false,
                Text = T("확인된 외장/USB 디스크 허용 (기본 해제)",
                    "Allow verified external/USB disk (off by default)"),
                AccessibleName = T("외장/USB 디스크 초기화 허용", "Allow initializing an external/USB disk"),
                AccessibleDescription = T("외장으로 확인된 대상에서만 선택할 수 있습니다. 기본 해제이며 내장/구분 불명 디스크의 안전 검사를 우회하지 않습니다.",
                    "Available only for a disk positively classified as external. Off by default; it does not bypass safeguards for internal or unknown disks.")
            };
            btnPartitionInitReturn = new Button {
                Location = new Point(15, 660), Size = new Size(540, 30),
                Text = T("WIM 적용으로 돌아가기 (대상 파티션 다시 선택)", "Return to WIM Apply (select target partitions again)"),
                Visible = false
            };
            btnPartitionInitReturn.Click += (s, e) => ReturnToWimApplyFromPartitionInitialization();

            lblPartitionInitLayout = new Label { Location = new Point(15, 194), Size = new Size(65, 24), Text = T("프리셋:", "Preset:") };
            cmbPartitionInitLayout = new ComboBox {
                Location = new Point(82, 191), Size = new Size(473, 26), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = T("파티션 레이아웃 프리셋", "Partition layout preset")
            };
            cmbPartitionInitLayout.Items.AddRange(new object[] {
                T("표준 · UEFI/GPT · ESP 최소 크기", "Standard · UEFI/GPT · minimum ESP size"),
                T("권장 · UEFI/GPT · ESP 500 MB", "Recommended · UEFI/GPT · 500 MB ESP"),
                T("표준 · BIOS/MBR · 시스템 100 MB", "Standard · BIOS/MBR · 100 MB system"),
                T("권장 · BIOS/MBR · 시스템 500 MB", "Recommended · BIOS/MBR · 500 MB system")
            });
            cmbPartitionInitLayout.SelectedIndex = 0;
            lblPartitionInitTargetNumber = new Label {
                AutoSize = false,
                Text = T("대상 디스크 번호:", "Target disk number:"),
                AccessibleName = T("대상 디스크 번호 선택", "Select target disk number")
            };
            cmbPartitionInitTargetNumber = new ComboBox {
                DropDownStyle = ComboBoxStyle.DropDownList,
                AccessibleName = T("초기화할 물리 디스크 번호", "Physical disk number to initialize")
            };
            numPartitionInitSize = new NumericUpDown {
                Minimum = 100, Maximum = 2048, Value = 500,
                Increment = 50, Visible = false, AccessibleName = T("부팅 또는 시스템 파티션 크기(MB)", "Boot or system partition size (MB)")
            };
            lblPartitionInitSystemSize = new Label {
                AutoSize = false,
                Text = T("시스템 파티션 크기:", "System partition size:")
            };
            lblPartitionInitSizeNote = new Label {
                Location = new Point(15, 221), Size = new Size(540, 48), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = false, AutoSize = false, ForeColor = Color.Gray
            };
            lblPartitionInitConfirmPrompt = new Label {
                Location = new Point(15, 274), Size = new Size(540, 42), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = false, AutoSize = false, ForeColor = Color.Firebrick
            };
            btnPartitionInitExecute = new Button {
                Location = new Point(425, 317), Size = new Size(130, 32), Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Text = T("초기화 및 생성", "Initialize disk"), BackColor = Color.LightCoral, Enabled = false
            };
            linkPartitionInitDocs = new LinkLabel {
                Location = new Point(15, 354), Size = new Size(540, 34), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Text = T("Microsoft 구성 안내: UEFI/GPT | BIOS/MBR",
                    "Microsoft layout guide: UEFI/GPT | BIOS/MBR")
            };
            lblPartitionInitLog = new Label { Location = new Point(15, 393), Size = new Size(540, 20), Text = T("실행 결과:", "Operation result:") };
            txtPartitionInitLog = new TextBox {
                Location = new Point(15, 416), Size = new Size(540, 90), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Multiline = true, ReadOnly = true, WordWrap = true, ScrollBars = ScrollBars.Vertical,
                AccessibleName = T("파티션 초기화 실행 결과 및 로그", "Partition initialization result and log")
            };
            linkPartitionInitDocs.LinkClicked += (s, e) => {
                string url = IsGptPartitionInitializationPreset(cmbPartitionInitLayout.SelectedIndex)
                    ? "https://learn.microsoft.com/ko-kr/windows-hardware/manufacture/desktop/configure-uefigpt-based-hard-drive-partitions?view=windows-11"
                    : "https://learn.microsoft.com/ko-kr/windows-hardware/manufacture/desktop/configure-biosmbr-based-hard-drive-partitions?view=windows-11";
                try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); }
                catch (Exception ex) { MessageBox.Show(T("Microsoft 문서를 열 수 없습니다: ", "Could not open Microsoft documentation: ") + ex.Message, T("오류", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
            };

            btnPartitionInitRefresh.Click += (s, e) => RefreshPartitionInitializationInventory();
            cmbPartitionInitDisk.SelectedIndexChanged += (s, e) => {
                PartitionInitializationChoice selectedChoice = cmbPartitionInitDisk.SelectedItem as PartitionInitializationChoice;
                bool selectedExternal = selectedChoice != null && selectedChoice.Target != null &&
                    string.Equals(selectedChoice.Target.MediaClassification, "External", StringComparison.OrdinalIgnoreCase);
                chkPartitionInitAllowExternal.Checked = false;
                chkPartitionInitAllowExternal.Visible = true;
                chkPartitionInitAllowExternal.Enabled = selectedExternal;
                lblPartitionInitStep2.Visible = true;
                if (!partitionInitSelectionSyncing) {
                    partitionInitSelectionSyncing = true;
                    try {
                        cmbPartitionInitTargetNumber.SelectedIndex = selectedChoice == null
                            ? -1
                            : FindPartitionInitializationNumberIndex(cmbPartitionInitTargetNumber,
                                selectedChoice.Target.DiskNumber);
                    }
                    finally { partitionInitSelectionSyncing = false; }
                }
                UpdatePartitionInitializationSizeRules();
                LayoutPartitionInitializationTab();
                UpdatePartitionInitializationState();
            };
            cmbPartitionInitTargetNumber.SelectedIndexChanged += (s, e) => {
                if (partitionInitSelectionSyncing) return;
                PartitionInitializationNumberChoice numberChoice = cmbPartitionInitTargetNumber.SelectedItem as PartitionInitializationNumberChoice;
                if (numberChoice == null) return;
                int diskIndex = FindPartitionInitializationDiskIndex(cmbPartitionInitDisk, numberChoice.DiskNumber);
                if (diskIndex < 0) {
                    partitionInitSelectionSyncing = true;
                    try {
                        cmbPartitionInitTargetNumber.SelectedIndex = -1;
                        cmbPartitionInitDisk.SelectedIndex = -1;
                    } finally { partitionInitSelectionSyncing = false; }
                    lblPartitionInitStatus.Text = T("선택한 디스크 번호가 현재 인벤토리에 없습니다. 목록을 새로고침하세요.",
                        "The selected disk number is not in the current inventory. Refresh the list.");
                    SetPartitionStatusAppearance(lblPartitionInitStatus, true, false);
                    return;
                }
                cmbPartitionInitDisk.SelectedIndex = diskIndex;
            };
            cmbPartitionInitDisk.DrawItem += (s, e) => DrawPartitionInitializationDiskChoice(e);
            chkPartitionInitAllowExternal.CheckedChanged += (s, e) => {
                UpdatePartitionInitializationSizeRules();
                UpdatePartitionInitializationState();
            };
            cmbPartitionInitLayout.SelectedIndexChanged += (s, e) => {
                UpdatePartitionInitializationSizeRules();
                if (cmbPartitionInitDisk.SelectedIndex >= 0)
                    RefreshPartitionInitializationChoiceReasons();
                UpdatePartitionInitializationState();
            };
            btnPartitionInitExecute.Click += (s, e) => ExecutePartitionInitialization();

            partitionInitPanel.Controls.Add(lblPartitionInitIntro);
            partitionInitPanel.Controls.Add(lblPartitionInitStep1);
            partitionInitPanel.Controls.Add(lblPartitionInitDisk); partitionInitPanel.Controls.Add(cmbPartitionInitDisk); partitionInitPanel.Controls.Add(btnPartitionInitRefresh);
            partitionInitPanel.Controls.Add(lblPartitionInitStatus);
            partitionInitPanel.Controls.Add(lblPartitionInitStep2); partitionInitPanel.Controls.Add(chkPartitionInitAllowExternal);
            partitionInitPanel.Controls.Add(lblPartitionInitStep3);
            partitionInitPanel.Controls.Add(lblPartitionInitLayout); partitionInitPanel.Controls.Add(cmbPartitionInitLayout);
            partitionInitPanel.Controls.Add(lblPartitionInitTargetNumber); partitionInitPanel.Controls.Add(cmbPartitionInitTargetNumber);
            partitionInitPanel.Controls.Add(lblPartitionInitSystemSize);
            partitionInitPanel.Controls.Add(lblPartitionInitSizeNote); partitionInitPanel.Controls.Add(linkPartitionInitDocs);
            partitionInitPanel.Controls.Add(lblPartitionInitStep4); partitionInitPanel.Controls.Add(lblPartitionInitConfirmPrompt);
            partitionInitPanel.Controls.Add(btnPartitionInitExecute);
            partitionInitPanel.Controls.Add(lblPartitionInitStep5); partitionInitPanel.Controls.Add(lblPartitionInitLog);
            partitionInitPanel.Controls.Add(txtPartitionInitLog); partitionInitPanel.Controls.Add(btnPartitionInitReturn);
            tab.AutoScroll = true;
            tab.Controls.Add(partitionInitPanel);
            tab.Resize += (s, e) => LayoutPartitionInitializationTab();
            lblPartitionInitStatus.TextChanged += (s, e) => LayoutPartitionInitializationTab();
            LayoutPartitionInitializationTab();
            UpdatePartitionInitializationSizeRules();
            UpdatePartitionInitializationState();
        }

        private static int FindPartitionInitializationNumberIndex(ComboBox numberComboBox, int diskNumber)
        {
            if (numberComboBox == null) return -1;
            for (int i = 0; i < numberComboBox.Items.Count; i++) {
                PartitionInitializationNumberChoice choice = numberComboBox.Items[i] as PartitionInitializationNumberChoice;
                if (choice != null && choice.DiskNumber == diskNumber) return i;
            }
            return -1;
        }

        private static int FindPartitionInitializationDiskIndex(ComboBox diskComboBox, int diskNumber)
        {
            if (diskComboBox == null) return -1;
            for (int i = 0; i < diskComboBox.Items.Count; i++) {
                PartitionInitializationChoice choice = diskComboBox.Items[i] as PartitionInitializationChoice;
                if (choice != null && choice.Target != null && choice.Target.DiskNumber == diskNumber) return i;
            }
            return -1;
        }

        private void ReturnToWimApplyFromPartitionInitialization()
        {
            if (!partitionInitReturnAvailable) return;
            if (isTaskRunning || partitionInitInventoryLoading) {
                lblPartitionInitStatus.Text = isTaskRunning
                    ? T("다른 작업이 실행 중이므로 WIM 적용으로 돌아갈 수 없습니다.",
                        "Cannot return to WIM Apply while another operation is running.")
                    : T("디스크 목록을 새로 고치는 중입니다. 조회가 끝난 뒤 다시 시도하세요.",
                        "Disk inventory is refreshing. Try again after the query completes.");
                SetPartitionStatusAppearance(lblPartitionInitStatus, true, false);
                LayoutPartitionInitializationTab();
                return;
            }
            openingApplyFromPartitionInitReturn = true;
            try {
                BtnApplyImg_Click(btnApplyImg, EventArgs.Empty);
            } finally {
                openingApplyFromPartitionInitReturn = false;
            }
        }

        private void LayoutPartitionInitializationTab()
        {
            if (partitionInitLayoutUpdating || tabPartitionInit == null || partitionInitPanel == null) return;
            partitionInitLayoutUpdating = true;
            try {
                int panelWidth = Math.Max(250, tabPartitionInit.ClientSize.Width - 32);
                int contentWidth = Math.Max(220, panelWidth - 30);
                partitionInitPanel.Location = new Point(0, 0);
                partitionInitPanel.Width = panelWidth;
                cmbPartitionInitDisk.DropDownWidth = Math.Min(700, Math.Max(220, contentWidth));
                int left = 15;
                int y = 10;

                lblPartitionInitStep1.SetBounds(left, y, contentWidth, 24);
                y += 26;
                int introHeight = MeasurePartitionInitializationLabelHeight(lblPartitionInitIntro, contentWidth, 40);
                lblPartitionInitIntro.SetBounds(left, y, contentWidth, introHeight);
                y += introHeight + 8;

                if (contentWidth >= 450) {
                    lblPartitionInitDisk.SetBounds(left, y + 3, 65, 24);
                    int buttonWidth = 100;
                    int comboLeft = 82;
                    cmbPartitionInitDisk.SetBounds(comboLeft, y, Math.Max(140, contentWidth - comboLeft - buttonWidth - 10), 42);
                    btnPartitionInitRefresh.SetBounds(left + contentWidth - buttonWidth, y - 1, buttonWidth, 30);
                    y += 48;
                } else {
                    lblPartitionInitDisk.SetBounds(left, y + 2, contentWidth, 22);
                    y += 24;
                    cmbPartitionInitDisk.SetBounds(left, y, contentWidth, 42);
                    y += 46;
                    btnPartitionInitRefresh.SetBounds(left + contentWidth - 100, y, 100, 28);
                    y += 33;
                }

                int statusHeight = MeasurePartitionInitializationLabelHeight(lblPartitionInitStatus, contentWidth, 56);
                lblPartitionInitStatus.SetBounds(left, y, contentWidth, statusHeight);
                y += statusHeight + 6;

                lblPartitionInitStep2.SetBounds(left, y, contentWidth, 24);
                y += 26;
                int externalHeight = MeasurePartitionInitializationLabelHeight(chkPartitionInitAllowExternal, contentWidth, 30);
                chkPartitionInitAllowExternal.SetBounds(left, y, contentWidth, externalHeight);
                y += externalHeight + 8;

                lblPartitionInitStep3.SetBounds(left, y, contentWidth, 24);
                y += 26;
                lblPartitionInitLayout.SetBounds(left, y + 2, 65, 24);
                cmbPartitionInitLayout.SetBounds(82, y, Math.Max(140, contentWidth - 82), 28);
                y += 34;

                lblPartitionInitTargetNumber.SetBounds(left, y + 2, 150, 24);
                cmbPartitionInitTargetNumber.SetBounds(left + 155, y, Math.Min(160, Math.Max(65, contentWidth - 155)), 28);
                y += 34;

                int sizeNoteHeight = MeasurePartitionInitializationLabelHeight(lblPartitionInitSystemSize, contentWidth, 24);
                lblPartitionInitSystemSize.SetBounds(left, y, contentWidth, sizeNoteHeight);
                y += sizeNoteHeight + 4;

                int noteHeight = MeasurePartitionInitializationLabelHeight(lblPartitionInitSizeNote, contentWidth, 48);
                lblPartitionInitSizeNote.SetBounds(left, y, contentWidth, noteHeight);
                y += noteHeight + 5;

                int docsHeight = MeasurePartitionInitializationLabelHeight(linkPartitionInitDocs, contentWidth, 24);
                linkPartitionInitDocs.SetBounds(left, y, contentWidth, docsHeight);
                y += docsHeight + 6;

                lblPartitionInitStep4.SetBounds(left, y, contentWidth, 24);
                y += 26;
                int confirmationHeight = MeasurePartitionInitializationLabelHeight(lblPartitionInitConfirmPrompt, contentWidth, 42);
                lblPartitionInitConfirmPrompt.SetBounds(left, y, contentWidth, confirmationHeight);
                y += confirmationHeight + 5;
                btnPartitionInitExecute.SetBounds(left, y, contentWidth, 34);
                y += 40;

                lblPartitionInitStep5.SetBounds(left, y, contentWidth, 24);
                y += 26;
                lblPartitionInitLog.SetBounds(left, y, contentWidth, 20);
                y += 22;
                txtPartitionInitLog.SetBounds(left, y, contentWidth, 90);
                y += 98;

                btnPartitionInitReturn.Visible = partitionInitReturnAvailable;
                if (partitionInitReturnAvailable) {
                    btnPartitionInitReturn.SetBounds(left, y, contentWidth, 32);
                    y += 38;
                }

                partitionInitPanel.Height = y + 8;
                tabPartitionInit.AutoScrollMinSize = new Size(partitionInitPanel.Width + 16, partitionInitPanel.Height + 16);
            } finally {
                partitionInitLayoutUpdating = false;
            }
        }

        private static int MeasurePartitionInitializationLabelHeight(Control control, int width, int minimumHeight)
        {
            if (control == null || string.IsNullOrEmpty(control.Text)) return minimumHeight;
            Size measured = TextRenderer.MeasureText(control.Text, control.Font, new Size(Math.Max(1, width), 4096),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding);
            return Math.Max(minimumHeight, measured.Height + 8);
        }

        private void RefreshPartitionInitializationInventory()
        {
            if (partitionInitInventoryLoading) return;
            if (isTaskRunning) {
                lblPartitionInitStatus.Text = T("다른 작업이 실행 중이므로 디스크 목록을 새로 고칠 수 없습니다.",
                    "Disk inventory cannot be refreshed while another operation is running.");
                lblPartitionInitStatus.ForeColor = GetPartitionInitializationStatusColor(Color.OrangeRed);
                return;
            }
            partitionInitInventoryLoading = true;
            btnPartitionInitRefresh.Enabled = false;
            btnPartitionInitExecute.Enabled = false;
            cmbPartitionInitDisk.Enabled = false;
            cmbPartitionInitTargetNumber.Enabled = false;
            cmbPartitionInitDisk.Items.Clear();
            cmbPartitionInitDisk.SelectedIndex = -1;
            cmbPartitionInitTargetNumber.Items.Clear();
            cmbPartitionInitTargetNumber.SelectedIndex = -1;
            chkPartitionInitAllowExternal.Checked = false;
            chkPartitionInitAllowExternal.Visible = true;
            chkPartitionInitAllowExternal.Enabled = false;
            lblPartitionInitStep2.Visible = true;
            lblPartitionInitStatus.Text = T("Windows에서 물리 디스크 목록을 조회 중입니다...",
                "Querying the Windows physical-disk inventory...");
            lblPartitionInitStatus.ForeColor = GetPartitionInitializationStatusColor(Color.DarkOrange);
            ThreadPool.QueueUserWorkItem(state => {
                List<DiskInitializationTarget> disks = null;
                string loadError = null;
                try { disks = GetDiskInitializationTargets(); }
                catch (Exception ex) { loadError = ex.Message; }
                SafeUiInvoke(() => {
                    partitionInitInventoryLoading = false;
                    if (loadError != null) {
                        lblPartitionInitStatus.Text = T("디스크 조회 실패 — 목록이 불완전하므로 실행할 수 없습니다: ",
                            "Disk query failed — the inventory is incomplete and execution is blocked: ") + loadError;
                        lblPartitionInitStatus.ForeColor = GetPartitionInitializationStatusColor(Color.OrangeRed);
                    } else {
                        foreach (DiskInitializationTarget disk in disks) {
                            string blockCode = GetPartitionInitializationValidationError(disk,
                                cmbPartitionInitLayout.SelectedIndex, Decimal.ToInt32(numPartitionInitSize.Value),
                                chkPartitionInitAllowExternal.Checked);
                            cmbPartitionInitDisk.Items.Add(new PartitionInitializationChoice {
                                Target = disk,
                                IsEnglish = currentLang == "en",
                                BlockReason = string.IsNullOrEmpty(blockCode) ? null : GetPartitionInitializationValidationMessage(blockCode)
                            });
                            cmbPartitionInitTargetNumber.Items.Add(new PartitionInitializationNumberChoice {
                                DiskNumber = disk.DiskNumber
                            });
                        }
                        cmbPartitionInitDisk.SelectedIndex = -1;
                        cmbPartitionInitTargetNumber.SelectedIndex = -1;
                        if (disks.Count == 0) {
                            lblPartitionInitStatus.Text = T("Windows에서 물리 디스크를 찾지 못했습니다. 장치 관리자/디스크 관리 상태를 확인하고 새로고침하세요.",
                                "Windows returned no physical disks. Check Device Manager/Disk Management, then refresh.");
                            lblPartitionInitStatus.ForeColor = GetPartitionInitializationStatusColor(Color.OrangeRed);
                        } else {
                            lblPartitionInitStatus.Text = string.Format(T("{0}개 디스크를 찾았습니다. 차단된 디스크도 목록에 표시됩니다. 선택해 상태와 사유를 확인하세요.",
                                "Found {0} disks. Blocked disks remain in the list; select one to inspect its status and reason."), disks.Count);
                            lblPartitionInitStatus.ForeColor = GetPartitionInitializationStatusColor(Color.DarkOrange);
                        }
                    }
                    cmbPartitionInitDisk.Enabled = true;
                    cmbPartitionInitTargetNumber.Enabled = true;
                    btnPartitionInitRefresh.Enabled = true;
                    UpdatePartitionInitializationSizeRules();
                    if (disks != null && disks.Count > 0) UpdatePartitionInitializationState();
                });
            });
        }

        private List<DiskInitializationTarget> GetDiskInitializationTargets()
        {
            string script =
                "$ErrorActionPreference = 'Stop'; " +
                "$physical = @(Get-CimInstance Win32_DiskDrive -ErrorAction Stop); " +
                "$systemLetter = ([string]$env:SystemDrive).TrimEnd(':'); " +
                "if ([string]::IsNullOrWhiteSpace($systemLetter)) { throw 'Windows SystemDrive is unavailable.' }; " +
                "$osPartition = Get-Partition -DriveLetter $systemLetter -ErrorAction Stop | Select-Object -First 1; " +
                "if (-not $osPartition) { throw 'Windows SystemDrive could not be mapped to a physical disk.' }; " +
                "Get-Disk | Sort-Object Number | ForEach-Object { " +
                "$d = $_; $partitionError = ''; try { $parts = @(Get-Partition -DiskNumber $d.Number -ErrorAction Stop | Sort-Object PartitionNumber) } catch { $parts = @(); $partitionError = $_.Exception.Message }; " +
                "$physicalDisk = $physical | Where-Object { [int]$_.Index -eq [int]$d.Number } | Select-Object -First 1; " +
                "$busName = ([string]$d.BusType).Trim(); $pnpId = if ($physicalDisk) { [string]$physicalDisk.PNPDeviceID } else { '' }; " +
                "$interfaceName = if ($physicalDisk) { [string]$physicalDisk.InterfaceType } else { '' }; " +
                "$mediaName = if ($physicalDisk) { [string]$physicalDisk.MediaType } else { '' }; " +
                "$externalEvidence = @(); " +
                "if ($busName -in @('USB','SD','1394')) { $externalEvidence += ('BusType=' + $busName) }; " +
                "if ($pnpId -match 'USB|USBSTOR|SD|1394|IEEE1394') { $externalEvidence += 'PNPDeviceID indicates USB/SD/1394 transport or bridge' }; " +
                "if ($interfaceName -match 'USB|1394') { $externalEvidence += ('InterfaceType=' + $interfaceName) }; " +
                "if ($mediaName -match 'External|Removable') { $externalEvidence += ('MediaType=' + $mediaName) }; " +
                "$removable = [bool]$d.IsRemovable -or ($mediaName -match 'Removable'); " +
                "$mediaClass = 'Unknown'; $mediaEvidence = 'insufficient transport evidence'; " +
                "if ($externalEvidence.Count -gt 0) { $mediaClass = 'External'; $mediaEvidence = [string]::Join('; ', $externalEvidence) } " +
                "elseif (-not $removable -and $busName -in @('ATA','SATA','SAS','NVMe') -and $physicalDisk -and -not [string]::IsNullOrWhiteSpace($pnpId)) { " +
                "$mediaClass = 'Internal'; $mediaEvidence = ('BusType=' + $busName + '; device PNP identity present; no external/removable signal') }; " +
                "$external = $mediaClass -eq 'External'; " +
                "$dynamic = @($parts | Where-Object { ([string]$_.Type) -match 'Dynamic|LDM' -or " +
                "([string]$_.Type) -notin @('Basic','System','Reserved','Recovery','Logical','Extended') }).Count -gt 0; " +
                "$currentOs = ([int]$osPartition.DiskNumber -eq [int]$d.Number); " +
                "$rows = @(); $driveDetails = @(); foreach ($p in $parts) { $v = $null; $volumeError = ''; try { $v = Get-Volume -Partition $p -ErrorAction Stop } catch { $volumeError = $_.Exception.Message }; " +
                "$fs = if ($v) { [string]$v.FileSystem } else { '' }; $letter = if ($v) { [string]$v.DriveLetter } else { '' }; " +
                "$label = if ($v) { [string]$v.FileSystemLabel } else { '' }; " +
                "$labelEncoded = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($label)); " +
                "$windowsMarker = $false; if (-not [string]::IsNullOrWhiteSpace($letter)) { $windowsMarker = Test-Path -LiteralPath ($letter + ':\\Windows\\System32\\Config\\SYSTEM') -PathType Leaf }; " +
                "$rows += ('{0},{1},{2},{3},{4},{5},{6}' -f [int]$p.PartitionNumber, ([string]$p.Type).Replace(',',' '), " +
                "([string]$p.GptType).Trim().Trim('{','}'), ([string]$p.MbrType), " +
                "[string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0}', [long]$p.Size), " +
                "([bool]$p.IsActive).ToString(), $fs) + ',' + $labelEncoded + ',' + ([bool]$windowsMarker).ToString(); " +
                "$driveText = if ($volumeError) { 'volume information unavailable' } elseif ([string]::IsNullOrWhiteSpace($letter)) { 'no drive letter' } else { $letter + ':' }; " +
                "if (-not [string]::IsNullOrWhiteSpace($label)) { $driveText += ' (' + $label + ')' }; " +
                "$driveDetails += ('Partition {0}: {1}' -f [int]$p.PartitionNumber, $driveText) }; " +
                "$fingerprint = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes(($rows -join ';'))); " +
                "$driveSummary = if ($partitionError) { '' } elseif ($driveDetails.Count -eq 0) { 'No partitions / no drive letters' } else { [string]::Join('; ', $driveDetails) }; " +
                "$model = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes([string]$d.FriendlyName)); " +
                "$serial = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes([string]$d.SerialNumber)); " +
                "$unique = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes([string]$d.UniqueId)); " +
                "$bus = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes([string]$d.BusType)); " +
                "$driveSummaryEncoded = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes([string]$driveSummary)); " +
                "$partitionErrorEncoded = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes([string]$partitionError)); " +
                "$operationalStatus = [string]::Join(',', @($d.OperationalStatus | ForEach-Object { ([string]$_).Trim() } | Where-Object { $_ -ne '' })); " +
                "$diskStatus = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes(($operationalStatus + ' / ' + [string]$d.HealthStatus))); " +
                "$isHealthy = [string]$d.HealthStatus -eq 'Healthy'; " +
                "$operationalStatusEncoded = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($operationalStatus)); " +
                "$size = [string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0}', [long]$d.Size); " +
                "$logical = [string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0}', [long]$d.LogicalSectorSize); " +
                "$physicalSize = [string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0}', [long]$d.PhysicalSectorSize); " +
                "$mediaClassEncoded = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($mediaClass)); " +
                "$mediaEvidenceEncoded = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($mediaEvidence)); " +
                "'{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}|{8}|{9}|{10}|{11}|{12}|{13}|{14}|{15}|{16}|{17}|{18}|{19}|{20}|{21}|{22}|{23}|{24}|{25}|{26}|{27}' -f " +
                "$d.Number, $size, [string]$d.PartitionStyle, ([bool]$d.IsSystem), ([bool]$d.IsBoot), " +
                "([bool]$d.IsOffline), ([bool]$d.IsReadOnly), ([bool]$d.IsClustered), ([bool]$removable), " +
                "([bool]$external), ([bool]$physicalDisk), ([bool]$dynamic), $bus, $model, $serial, $unique, " +
                "$logical, $physicalSize, $(if ($partitionError) { -1 } else { $parts.Count }), ([bool]$currentOs), $fingerprint, " +
                "$operationalStatusEncoded, ([bool]$isHealthy), $diskStatus, $driveSummaryEncoded, $partitionErrorEncoded, " +
                "$mediaClassEncoded, $mediaEvidenceEncoded }";
            ProcessStartInfo psi = new ProcessStartInfo {
                FileName = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell\\v1.0\\powershell.exe"),
                Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " +
                    Convert.ToBase64String(Encoding.Unicode.GetBytes(script)),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.Default,
                StandardErrorEncoding = Encoding.Default,
                CreateNoWindow = true
            };
            string output, error;
            int exitCode = RunProcessAndCapture(psi, out output, out error);
            if (exitCode != 0) throw new InvalidOperationException(string.IsNullOrWhiteSpace(error)
                ? "PowerShell Get-Disk/Get-Partition failed." : error.Trim());
            return ParseDiskInitializationOutput(output);
        }

        private static bool IsDiskInitializationOperationalStatusReady(string operationalStatus)
        {
            if (string.IsNullOrWhiteSpace(operationalStatus)) return false;
            string[] statuses = operationalStatus.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(status => status.Trim()).Where(status => status.Length > 0).ToArray();
            return statuses.Any(status => string.Equals(status, "Online", StringComparison.OrdinalIgnoreCase)) &&
                statuses.All(status =>
                string.Equals(status, "Online", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(status, "OK", StringComparison.OrdinalIgnoreCase));
        }

        private static List<DiskInitializationTarget> ParseDiskInitializationOutput(string output)
        {
            List<DiskInitializationTarget> disks = new List<DiskInitializationTarget>();
            foreach (string line in (output ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) {
                string[] fields = line.Split('|');
                int number, partitionCount;
                long size, logical, physical;
                if (fields.Length != 28 ||
                    !int.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out number) ||
                    !long.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out size) ||
                    !long.TryParse(fields[16], NumberStyles.Integer, CultureInfo.InvariantCulture, out logical) ||
                    !long.TryParse(fields[17], NumberStyles.Integer, CultureInfo.InvariantCulture, out physical) ||
                    !int.TryParse(fields[18], NumberStyles.Integer, CultureInfo.InvariantCulture, out partitionCount)) {
                    throw new InvalidOperationException("Unexpected Get-Disk initialization inventory output.");
                }
                Func<int, bool> parseBool = index => {
                    bool value;
                    if (!bool.TryParse(fields[index], out value))
                        throw new InvalidOperationException("Invalid boolean field in Get-Disk initialization inventory.");
                    return value;
                };
                Func<int, string> decode = index => {
                    if (string.IsNullOrEmpty(fields[index])) return "";
                    try { return new UTF8Encoding(false, true).GetString(Convert.FromBase64String(fields[index])); }
                    catch (Exception ex) { throw new InvalidOperationException("Invalid encoded disk identity field.", ex); }
                };
                string fingerprint = "";
                if (!string.IsNullOrEmpty(fields[20])) {
                    try { fingerprint = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(fields[20])); }
                    catch (Exception ex) { throw new InvalidOperationException("Invalid encoded partition fingerprint.", ex); }
                }
                string operationalStatus = decode(21);
                disks.Add(new DiskInitializationTarget {
                    DiskNumber = number, SizeBytes = size, PartitionStyle = fields[2].Trim(),
                    IsSystemDisk = parseBool(3), IsBootDisk = parseBool(4), IsOffline = parseBool(5),
                    IsReadOnly = parseBool(6), IsClustered = parseBool(7), IsRemovable = parseBool(8),
                    IsExternal = parseBool(9), IsPhysicalDeviceVerified = parseBool(10),
                    IsDynamic = parseBool(11), IsOnline = IsDiskInitializationOperationalStatusReady(operationalStatus), IsHealthy = parseBool(22),
                    BusType = decode(12), Model = decode(13), SerialNumber = decode(14), UniqueId = decode(15),
                    LogicalSectorSize = logical,
                    PhysicalSectorSize = physical, PartitionCount = partitionCount, OperationalStatus = decode(23),
                    IsCurrentWindowsDisk = parseBool(19), PartitionFingerprint = fingerprint,
                    DriveSummary = decode(24), PartitionInventoryError = decode(25),
                    MediaClassification = decode(26), ClassificationEvidence = decode(27)
                });
            }
            return disks;
        }

        private static bool IsGptPartitionInitializationPreset(int presetIndex)
        {
            return presetIndex == 0 || presetIndex == 1;
        }

        private static bool IsRecommendedPartitionInitializationPreset(int presetIndex)
        {
            return presetIndex == 1 || presetIndex == 3;
        }

        private static int GetPartitionInitializationPresetSystemSizeMB(int presetIndex, DiskInitializationTarget target)
        {
            if (presetIndex == 0) {
                long minimumEsp = GetPartitionInitializationMinimumEspSizeMB(target);
                return minimumEsp > 0 ? (int)minimumEsp : -1;
            }
            if (presetIndex == 1 || presetIndex == 3) return 500;
            if (presetIndex == 2) return 100;
            return -1;
        }

        private void RefreshPartitionInitializationChoiceReasons()
        {
            if (cmbPartitionInitDisk == null) return;
            foreach (object item in cmbPartitionInitDisk.Items) {
                PartitionInitializationChoice diskChoice = item as PartitionInitializationChoice;
                if (diskChoice == null) continue;
                string error = GetPartitionInitializationValidationError(diskChoice.Target,
                    cmbPartitionInitLayout.SelectedIndex, Decimal.ToInt32(numPartitionInitSize.Value),
                    chkPartitionInitAllowExternal != null && chkPartitionInitAllowExternal.Checked);
                diskChoice.BlockReason = string.IsNullOrEmpty(error) ? null : GetPartitionInitializationValidationMessage(error);
            }
            cmbPartitionInitDisk.Refresh();
        }

        private void UpdatePartitionInitializationSizeRules()
        {
            PartitionInitializationChoice choice = cmbPartitionInitDisk == null
                ? null : cmbPartitionInitDisk.SelectedItem as PartitionInitializationChoice;
            int presetIndex = cmbPartitionInitLayout == null ? -1 : cmbPartitionInitLayout.SelectedIndex;
            int sizeMB = GetPartitionInitializationPresetSystemSizeMB(presetIndex, choice == null ? null : choice.Target);
            if (sizeMB <= 0) sizeMB = 200;
            numPartitionInitSize.Minimum = Math.Max(100, Math.Min(2048, sizeMB));
            numPartitionInitSize.Value = numPartitionInitSize.Minimum;
            bool gpt = IsGptPartitionInitializationPreset(presetIndex);
            string sizeText = sizeMB.ToString(CultureInfo.InvariantCulture);
            lblPartitionInitSystemSize.Text = string.Format(T("시스템/ESP 파티션 크기: {0} MB ({1})",
                "System/ESP partition size: {0} MB ({1})"), sizeText,
                IsRecommendedPartitionInitializationPreset(presetIndex)
                    ? T("도구 권장", "tool recommendation")
                    : T("Microsoft 최소", "Microsoft minimum"));
            if (!gpt) {
                lblPartitionInitSizeNote.Text = T(
                    "BIOS/MBR · 활성 NTFS 시스템 + NTFS Windows(남은 공간). 시스템 크기: Microsoft 최소 100MB / 도구 권장 500MB. WinRE/복구 파티션은 만들지 않습니다.",
                    "BIOS/MBR · active NTFS system + NTFS Windows (remaining space). System size: Microsoft minimum 100 MB / tool recommendation 500 MB. No WinRE/recovery partition is created.");
            } else {
                long minimumEspSizeMB = GetPartitionInitializationMinimumEspSizeMB(choice == null ? null : choice.Target);
                string minimumText = minimumEspSizeMB > 0
                    ? minimumEspSizeMB.ToString(CultureInfo.InvariantCulture)
                    : T("확인 불가", "unknown");
                lblPartitionInitSizeNote.Text = string.Format(T(
                    "UEFI/GPT · FAT32 ESP + 미포맷 MSR 16MB + NTFS Windows(남은 공간). ESP: Microsoft 최소 {0}MB / 도구 권장 500MB. WinRE/복구 파티션은 만들지 않습니다.",
                    "UEFI/GPT · FAT32 ESP + unformatted 16 MB MSR + NTFS Windows (remaining space). ESP: Microsoft minimum {0} MB / tool recommendation 500 MB. No WinRE/recovery partition is created."),
                    minimumText);
            }
            RefreshPartitionInitializationChoiceReasons();
        }

        private void DrawPartitionInitializationDiskChoice(DrawItemEventArgs e)
        {
            PartitionInitializationChoice choice = e.Index >= 0 && e.Index < cmbPartitionInitDisk.Items.Count
                ? cmbPartitionInitDisk.Items[e.Index] as PartitionInitializationChoice
                : cmbPartitionInitDisk.SelectedItem as PartitionInitializationChoice;
            if (choice == null) return;
            bool blocked = !string.IsNullOrEmpty(choice.BlockReason);
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool highContrast = SystemInformation.HighContrast;
            Color back = selected
                ? (highContrast || !isDarkMode ? SystemColors.Highlight : Color.FromArgb(65, 65, 70))
                : (highContrast ? SystemColors.Window : (isDarkMode ? darkCard : SystemColors.Window));
            Color fore = selected ? SystemColors.HighlightText :
                (highContrast ? SystemColors.WindowText :
                    (blocked ? (isDarkMode ? Color.SandyBrown : Color.Firebrick) :
                        (isDarkMode ? darkText : SystemColors.WindowText)));
            using (SolidBrush brush = new SolidBrush(back)) e.Graphics.FillRectangle(brush, e.Bounds);
            Rectangle textBounds = Rectangle.Inflate(e.Bounds, -6, -3);
            TextRenderer.DrawText(e.Graphics, choice.ToString(), cmbPartitionInitDisk.Font, textBounds, fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            e.DrawFocusRectangle();
        }

        private Color GetPartitionInitializationStatusColor(Color preferredColor)
        {
            return SystemInformation.HighContrast ? SystemColors.WindowText : preferredColor;
        }

        private string BuildPartitionInitializationDetails(PartitionInitializationChoice choice, string errorCode)
        {
            if (choice == null || choice.Target == null) return "";
            DiskInitializationTarget target = choice.Target;
            bool english = choice.IsEnglish;
            string driveSummary = string.IsNullOrWhiteSpace(target.DriveSummary)
                ? T("할당된 드라이브 문자 없음", "No drive letters assigned")
                : target.DriveSummary;
            string currentStyle = string.IsNullOrWhiteSpace(target.PartitionStyle)
                ? T("확인 안 됨", "unknown")
                : target.PartitionStyle;
            string details = target.ToDisplayString(english) + Environment.NewLine +
                string.Format(T("현재 파티션 구조: {0} · 볼륨/드라이브: {1}",
                    "Current partition structure: {0} · volumes/drives: {1}"), currentStyle, driveSummary) +
                Environment.NewLine +
                string.Format(T("현재 파티션 번호: {0}", "Current partition numbers: {0}"),
                    target.PartitionCount == 0 ? T("파티션 없음", "Partitions none") :
                    target.PartitionCount < 0 || !string.IsNullOrEmpty(target.PartitionInventoryError)
                        ? T("파티션 확인 불가", "Partitions unknown")
                        : target.GetPartitionNumbersSummary(english)) +
                Environment.NewLine +
                string.Format(T("현재 파티션 구조명: {0}", "Current partition roles: {0}"),
                    target.GetPartitionRolesSummary(english)) +
                Environment.NewLine +
                string.Format(T("선택한 새 구조: {0}", "Selected new structure: {0}"),
                    GetPartitionInitializationPresetDescription(cmbPartitionInitLayout.SelectedIndex, english));
            if (!string.IsNullOrWhiteSpace(target.ClassificationEvidence)) {
                details += Environment.NewLine + T("내장/외장 분류 근거: ", "Internal/external classification evidence: ") +
                    target.ClassificationEvidence.Trim();
            }
            if (!string.IsNullOrWhiteSpace(target.PartitionInventoryError)) {
                details += Environment.NewLine + T("파티션 목록을 읽지 못함: ", "Partition inventory could not be read: ") +
                    target.PartitionInventoryError;
            }
            details += Environment.NewLine + (string.IsNullOrEmpty(errorCode)
                ? T("선택 가능한 디스크입니다. 실행 직전에 다시 검사합니다.", "Eligible disk; it will be rechecked immediately before execution.")
                : T("차단 사유: ", "Blocked: ") + GetPartitionInitializationValidationMessage(errorCode));
            return details;
        }

        private static string GetPartitionInitializationPresetDescription(int presetIndex, bool english)
        {
            switch (presetIndex) {
                case 0:
                    return english
                        ? "Standard UEFI/GPT: minimum FAT32 ESP + unformatted 16 MB MSR + NTFS Windows partition"
                        : "표준 UEFI/GPT: 최소 FAT32 ESP + 미포맷 16 MB MSR + NTFS Windows 파티션";
                case 1:
                    return english
                        ? "Recommended UEFI/GPT: 500 MB FAT32 ESP + unformatted 16 MB MSR + NTFS Windows partition"
                        : "권장 UEFI/GPT: 500 MB FAT32 ESP + 미포맷 16 MB MSR + NTFS Windows 파티션";
                case 2:
                    return english
                        ? "Standard BIOS/MBR: 100 MB active NTFS system partition + NTFS Windows partition"
                        : "표준 BIOS/MBR: 100 MB 활성 NTFS 시스템 파티션 + NTFS Windows 파티션";
                case 3:
                    return english
                        ? "Recommended BIOS/MBR: 500 MB active NTFS system partition + NTFS Windows partition"
                        : "권장 BIOS/MBR: 500 MB 활성 NTFS 시스템 파티션 + NTFS Windows 파티션";
                default:
                    return english ? "Unknown preset" : "알 수 없는 프리셋";
            }
        }

        private void UpdatePartitionInitializationState()
        {
            if (cmbPartitionInitDisk == null) return;
            PartitionInitializationChoice choice = cmbPartitionInitDisk.SelectedItem as PartitionInitializationChoice;
            if (choice == null) {
                if (!partitionInitInventoryLoading && cmbPartitionInitDisk.Items.Count > 0) {
                    lblPartitionInitStatus.Text = T("디스크를 선택하세요. 차단 항목은 경고색으로 표시되며 선택하면 사유를 볼 수 있습니다.",
                        "Select a disk. Blocked entries use warning colors; select one to inspect the reason.");
                    lblPartitionInitStatus.ForeColor = GetPartitionInitializationStatusColor(Color.DarkOrange);
                }
                lblPartitionInitConfirmPrompt.Text = T("디스크 번호와 프리셋을 선택한 뒤 초기화를 누르고, 마지막 확인 창에서 대상과 데이터 삭제 경고를 확인하세요.",
                    "Select a disk and preset, then review the target and data-loss warning in the final confirmation dialog.");
                btnPartitionInitExecute.Enabled = false;
                return;
            }
            string error = GetPartitionInitializationValidationError(choice.Target, cmbPartitionInitLayout.SelectedIndex,
                Decimal.ToInt32(numPartitionInitSize.Value), chkPartitionInitAllowExternal.Checked);
            if (!string.IsNullOrEmpty(error)) {
                choice.BlockReason = GetPartitionInitializationValidationMessage(error);
                cmbPartitionInitDisk.Refresh();
                lblPartitionInitStatus.Text = BuildPartitionInitializationDetails(choice, error);
                lblPartitionInitStatus.ForeColor = GetPartitionInitializationStatusColor(Color.OrangeRed);
                lblPartitionInitConfirmPrompt.Text = T("차단된 디스크입니다. 새로고침하거나 목록에서 실행 가능한 대상을 선택하세요.",
                    "This disk is blocked. Refresh or choose an eligible target from the list.");
                btnPartitionInitExecute.Enabled = false;
                return;
            }
            DiskInitializationTarget target = choice.Target;
            lblPartitionInitStatus.Text = BuildPartitionInitializationDetails(choice, null);
            lblPartitionInitStatus.ForeColor = GetPartitionInitializationStatusColor(Color.DarkOrange);
            lblPartitionInitConfirmPrompt.Text = string.Format(T("대상 Disk {0} · {1} · {2:N1} GB. 레이아웃과 삭제 경고는 마지막 확인 창에서 확인하세요.",
                "Target Disk {0} · {1} · {2:N1} GB. Review the layout and data-loss warning in the final dialog."),
                target.DiskNumber, target.Model, target.SizeBytes / (1024.0 * 1024.0 * 1024.0));
            btnPartitionInitExecute.Enabled = !isTaskRunning;
        }

        private static long GetPartitionInitializationMinimumEspSizeMB(DiskInitializationTarget target)
        {
            if (target == null) return 200;
            if (target.LogicalSectorSize == 4096) return 300;
            if (target.LogicalSectorSize == 512) return 200;
            return -1;
        }

        private static long CalculateMinimumPartitionInitializationDiskSizeBytes(int layoutIndex, int systemPartitionSizeMB)
        {
            const long mb = 1024L * 1024L;
            const long minimumWindowsSizeMB = 20480L;
            const long alignmentReserveMB = 64L;
            long msrSizeMB = IsGptPartitionInitializationPreset(layoutIndex) ? 16L : 0L;
            return checked((systemPartitionSizeMB + msrSizeMB + minimumWindowsSizeMB + alignmentReserveMB) * mb);
        }

        private static string GetPartitionInitializationValidationError(DiskInitializationTarget target, int layoutIndex,
            int systemPartitionSizeMB, bool allowExternal)
        {
            if (target == null) return "missing-disk";
            if (target.DiskNumber < 0 || target.SizeBytes <= 0 ||
                string.IsNullOrWhiteSpace(target.Model) || string.IsNullOrWhiteSpace(target.UniqueId)) return "unknown-identity";
            if (target.IsSystemDisk || target.IsBootDisk || target.IsCurrentWindowsDisk) return "system-boot-disk";
            if (!target.IsPhysicalDeviceVerified) return "unknown-physical-device";
            if (target.IsOffline) return "offline-disk";
            if (!target.IsOnline || !target.IsHealthy) return "disk-not-ready";
            if (!string.Equals(target.MediaClassification, "Internal", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(target.MediaClassification, "External", StringComparison.OrdinalIgnoreCase)) return "unknown-media-type";
            if (string.Equals(target.MediaClassification, "External", StringComparison.OrdinalIgnoreCase) && !allowExternal) return "external-opt-in-required";
            if (target.IsRemovable && !target.IsExternal) return "unknown-media-type";
            if (target.IsReadOnly) return "read-only-disk";
            if (target.IsClustered) return "clustered-disk";
            if (target.IsDynamic) return "dynamic-disk";
            string bus = (target.BusType ?? "").Trim();
            string[] supportedBuses = { "ATA", "SATA", "SAS", "NVMe" };
            string[] externalBuses = { "USB", "SD", "1394" };
            bool knownExternalBus = externalBuses.Any(value => string.Equals(value, bus, StringComparison.OrdinalIgnoreCase));
            bool knownInternalBus = supportedBuses.Any(value => string.Equals(value, bus, StringComparison.OrdinalIgnoreCase));
            if (string.Equals(target.MediaClassification, "External", StringComparison.OrdinalIgnoreCase)
                    ? !knownExternalBus
                    : !knownInternalBus)
                return "unknown-bus";
            if (target.PartitionStyle != "GPT" && target.PartitionStyle != "MBR" && target.PartitionStyle != "RAW")
                return "unknown-layout";
            if (target.LogicalSectorSize != 512 && target.LogicalSectorSize != 4096) return "unknown-sector-size";
            if ((target.PhysicalSectorSize != 512 && target.PhysicalSectorSize != 4096) ||
                target.PhysicalSectorSize < target.LogicalSectorSize) return "unknown-sector-size";
            if (target.PartitionCount < 0) return "unknown-partitions";
            int fingerprintCount = string.IsNullOrEmpty(target.PartitionFingerprint)
                ? 0 : target.PartitionFingerprint.Split(';').Length;
            if (fingerprintCount != target.PartitionCount) return "unknown-partitions";
            if (layoutIndex < 0 || layoutIndex > 3) return "unknown-layout";
            int minimumSystemSize = GetPartitionInitializationPresetSystemSizeMB(layoutIndex, target);
            if (minimumSystemSize <= 0) return IsGptPartitionInitializationPreset(layoutIndex) ? "unknown-sector-size" : "unknown-layout";
            if (systemPartitionSizeMB != minimumSystemSize) return "invalid-system-size";
            if (!IsGptPartitionInitializationPreset(layoutIndex) && target.SizeBytes > 2L * 1024L * 1024L * 1024L * 1024L)
                return "mbr-capacity-limit";
            if (target.SizeBytes < CalculateMinimumPartitionInitializationDiskSizeBytes(layoutIndex, systemPartitionSizeMB))
                return "disk-too-small";
            return null;
        }

        private string GetPartitionInitializationValidationMessage(string errorCode)
        {
            switch (errorCode) {
                case "missing-disk":
                    return T("초기화할 디스크를 선택하세요. 기본 선택은 없습니다.", "Select a disk to initialize. No disk is selected by default.");
                case "unknown-identity":
                    return T("디스크 번호·모델·고유 ID 또는 용량을 확인할 수 없어 차단했습니다.", "Blocked because the disk number, model, unique ID, or capacity cannot be verified.");
                case "system-boot-disk":
                    return T("현재 Windows/부팅/시스템 디스크 또는 Windows 디스크 확인 실패로 초기화를 차단했습니다.", "Initialization is blocked for the current Windows, boot, or system disk, or because the Windows disk could not be verified.");
                case "unknown-physical-device":
                    return T("물리 디스크 모델/장치 정보를 확인하지 못해 차단했습니다. 장치 연결과 권한을 확인하고 다시 조회하세요.", "Blocked because physical device/model information could not be verified. Check the connection and permissions, then refresh.");
                case "disk-not-ready":
                    return T("디스크 상태가 Online/Healthy로 확인되지 않아 차단했습니다.", "Blocked because the disk status is not verified as Online and Healthy.");
                case "external-opt-in-required":
                    return T("USB/외장 디스크입니다. 해당 디스크를 지워도 되는 경우에만 위의 외장 디스크 허용을 선택하세요.", "This is a USB/external disk. Opt in above only if this disk may be erased.");
                case "unknown-media-type":
                    return T("내장/외장 매체를 운송 정보로 신뢰성 있게 구분할 수 없어 차단했습니다. USB 브리지·이동식 상태·장치 식별 정보를 확인하세요.",
                        "Blocked because transport evidence cannot reliably classify the device as internal or external. Check USB bridge, removable-media, and device identity signals.");
                case "offline-disk":
                    return T("오프라인 디스크는 초기화할 수 없습니다.", "Offline disks cannot be initialized.");
                case "read-only-disk":
                    return T("읽기 전용 디스크는 초기화할 수 없습니다.", "Read-only disks cannot be initialized.");
                case "clustered-disk":
                    return T("클러스터 디스크는 초기화할 수 없습니다.", "Clustered disks cannot be initialized.");
                case "dynamic-disk":
                    return T("동적 디스크 또는 종류가 불명확한 볼륨은 초기화할 수 없습니다.", "Dynamic disks or disks with an unclear volume type cannot be initialized.");
                case "unknown-bus":
                    return T("내부 또는 지원되는 외장 버스로 확인되지 않아 차단했습니다.", "Blocked because the device is not on a recognized internal or supported external bus.");
                case "unknown-layout":
                    return T("현재 디스크 파티션 스타일 또는 선택한 펌웨어 방식이 확인되지 않습니다.", "The current disk partition style or selected firmware layout cannot be verified.");
                case "unknown-sector-size":
                    return T("논리/물리 섹터 크기를 확인할 수 없어 안전한 파티션 크기를 계산할 수 없습니다.", "Logical/physical sector sizes are unknown, so a safe partition size cannot be calculated.");
                case "unknown-partitions":
                    return T("전체 파티션 목록을 정확히 읽지 못했습니다. 재조회 전까지 실행을 차단합니다.", "The full partition list could not be read consistently. Execution is blocked until a fresh inventory is available.");
                case "invalid-system-size":
                    return T("시스템/EFI 파티션 크기가 Microsoft 최소 또는 도구 입력 범위를 벗어났습니다.", "The system/EFI partition size is below the Microsoft minimum or outside this tool's allowed range.");
                case "mbr-capacity-limit":
                    return T("MBR은 2TiB를 초과하는 디스크에 사용할 수 없습니다. UEFI/GPT를 선택하세요.", "MBR cannot address disks larger than 2 TiB. Select UEFI/GPT.");
                case "disk-too-small":
                    return T("선택한 시스템 파티션과 최소 Windows 파티션 공간을 위한 디스크 용량이 부족합니다.", "The disk is too small for the selected system partition and minimum Windows partition space.");
                default:
                    return T("디스크가 안전 검사에 통과하지 못해 실행을 차단했습니다.", "The disk did not pass safety checks; execution is blocked.");
            }
        }

        private static string BuildPartitionInitializationDiskPartScript(DiskInitializationTarget target,
            int layoutIndex, int systemPartitionSizeMB, bool allowExternal)
        {
            string error = GetPartitionInitializationValidationError(target, layoutIndex, systemPartitionSizeMB, allowExternal);
            if (!string.IsNullOrEmpty(error))
                throw new InvalidOperationException("Disk initialization is blocked: " + error);
            StringBuilder script = new StringBuilder();
            script.AppendLine("select disk " + target.DiskNumber.ToString(CultureInfo.InvariantCulture));
            script.AppendLine("clean");
            if (IsGptPartitionInitializationPreset(layoutIndex)) {
                script.AppendLine("convert gpt");
                script.AppendLine("create partition efi size=" + systemPartitionSizeMB.ToString(CultureInfo.InvariantCulture));
                script.AppendLine("format quick fs=fat32 label=\"SYSTEM\"");
                script.AppendLine("create partition msr size=16");
                script.AppendLine("create partition primary");
                script.AppendLine("format quick fs=ntfs label=\"Windows\"");
            } else {
                script.AppendLine("convert mbr");
                script.AppendLine("create partition primary size=" + systemPartitionSizeMB.ToString(CultureInfo.InvariantCulture));
                script.AppendLine("format quick fs=ntfs label=\"System Reserved\"");
                script.AppendLine("active");
                script.AppendLine("create partition primary");
                script.AppendLine("format quick fs=ntfs label=\"Windows\"");
            }
            script.AppendLine("exit");
            return script.ToString();
        }

        private static bool AreSameDiskInitializationIdentity(DiskInitializationTarget expected, DiskInitializationTarget actual)
        {
            return expected != null && actual != null &&
                expected.DiskNumber == actual.DiskNumber &&
                expected.SizeBytes == actual.SizeBytes &&
                expected.LogicalSectorSize == actual.LogicalSectorSize &&
                expected.PhysicalSectorSize == actual.PhysicalSectorSize &&
                string.Equals(expected.Model, actual.Model, StringComparison.Ordinal) &&
                string.Equals(expected.SerialNumber, actual.SerialNumber, StringComparison.Ordinal) &&
                string.Equals(expected.UniqueId, actual.UniqueId, StringComparison.Ordinal) &&
                string.Equals(expected.BusType, actual.BusType, StringComparison.OrdinalIgnoreCase) &&
                expected.IsSystemDisk == actual.IsSystemDisk && expected.IsBootDisk == actual.IsBootDisk &&
                expected.IsOffline == actual.IsOffline && expected.IsReadOnly == actual.IsReadOnly &&
                expected.IsClustered == actual.IsClustered && expected.IsRemovable == actual.IsRemovable &&
                expected.IsExternal == actual.IsExternal &&
                string.Equals(expected.MediaClassification, actual.MediaClassification, StringComparison.Ordinal) &&
                string.Equals(expected.ClassificationEvidence, actual.ClassificationEvidence, StringComparison.Ordinal) &&
                expected.IsPhysicalDeviceVerified == actual.IsPhysicalDeviceVerified &&
                expected.IsOnline == actual.IsOnline && expected.IsHealthy == actual.IsHealthy &&
                string.Equals(expected.OperationalStatus, actual.OperationalStatus, StringComparison.Ordinal) &&
                expected.IsDynamic == actual.IsDynamic && expected.IsCurrentWindowsDisk == actual.IsCurrentWindowsDisk;
        }

        private static bool AreSameDiskInitializationSnapshot(DiskInitializationTarget expected, DiskInitializationTarget actual)
        {
            return AreSameDiskInitializationIdentity(expected, actual) &&
                string.Equals(expected.PartitionStyle, actual.PartitionStyle, StringComparison.OrdinalIgnoreCase) &&
                expected.PartitionCount == actual.PartitionCount &&
                string.Equals(expected.PartitionFingerprint, actual.PartitionFingerprint, StringComparison.Ordinal) &&
                string.Equals(expected.DriveSummary, actual.DriveSummary, StringComparison.Ordinal) &&
                string.Equals(expected.PartitionInventoryError, actual.PartitionInventoryError, StringComparison.Ordinal);
        }

        private static string GetPartitionInitializationPostconditionError(DiskInitializationTarget before,
            DiskInitializationTarget after, int layoutIndex, int systemPartitionSizeMB)
        {
            if (!AreSameDiskInitializationIdentity(before, after)) return "Disk identity or safety state changed.";
            bool gpt = IsGptPartitionInitializationPreset(layoutIndex);
            string expectedStyle = gpt ? "GPT" : "MBR";
            int expectedCount = gpt ? 3 : 2;
            if (!string.Equals(after.PartitionStyle, expectedStyle, StringComparison.OrdinalIgnoreCase) ||
                after.PartitionCount != expectedCount) return "The resulting partition style/count does not match the selected layout.";
            string[] rows = string.IsNullOrEmpty(after.PartitionFingerprint)
                ? new string[0] : after.PartitionFingerprint.Split(';');
            if (rows.Length != expectedCount) return "The resulting partition inventory is incomplete.";
            string[][] fields = new string[rows.Length][];
            for (int i = 0; i < rows.Length; i++) {
                fields[i] = rows[i].Split(',');
                if (fields[i].Length != 7) return "The resulting partition inventory is malformed.";
            }
            long mb = 1024L * 1024L;
            long systemBytes = (long)systemPartitionSizeMB * mb;
            long allowedDifference = mb;
            if (gpt) {
                if (fields[0][0] != "1" || !fields[0][2].Equals("c12a7328-f81f-11d2-ba4b-00a0c93ec93b", StringComparison.OrdinalIgnoreCase) ||
                    !fields[0][6].Equals("FAT32", StringComparison.OrdinalIgnoreCase) ||
                    fields[1][0] != "2" || !fields[1][2].Equals("e3c9e316-0b5c-4db8-817d-f92df00215ae", StringComparison.OrdinalIgnoreCase) ||
                    fields[1][6].Length != 0 || fields[2][0] != "3" ||
                    !fields[2][2].Equals("ebd0a0a2-b9e5-4433-87c0-68b6b72699c7", StringComparison.OrdinalIgnoreCase) ||
                    !fields[2][6].Equals("NTFS", StringComparison.OrdinalIgnoreCase))
                    return "The GPT ESP/MSR/Windows partition roles or file systems are incorrect.";
                long espBytes, msrBytes, windowsBytes;
                if (!long.TryParse(fields[0][4], NumberStyles.Integer, CultureInfo.InvariantCulture, out espBytes) ||
                    !long.TryParse(fields[1][4], NumberStyles.Integer, CultureInfo.InvariantCulture, out msrBytes) ||
                    !long.TryParse(fields[2][4], NumberStyles.Integer, CultureInfo.InvariantCulture, out windowsBytes) ||
                    Math.Abs(espBytes - systemBytes) > allowedDifference ||
                    Math.Abs(msrBytes - 16L * mb) > allowedDifference ||
                    windowsBytes < 20480L * mb || bool.Parse(fields[0][5]) || bool.Parse(fields[1][5]) || bool.Parse(fields[2][5]))
                    return "The GPT ESP/MSR/Windows partition sizes or flags are incorrect.";
            } else {
                if (fields[0][0] != "1" || !fields[0][6].Equals("NTFS", StringComparison.OrdinalIgnoreCase) ||
                    !bool.Parse(fields[0][5]) || fields[1][0] != "2" ||
                    !fields[1][6].Equals("NTFS", StringComparison.OrdinalIgnoreCase) || bool.Parse(fields[1][5]))
                    return "The MBR active system and Windows partition roles or file systems are incorrect.";
                long systemBytesActual, windowsBytes;
                if (!long.TryParse(fields[0][4], NumberStyles.Integer, CultureInfo.InvariantCulture, out systemBytesActual) ||
                    !long.TryParse(fields[1][4], NumberStyles.Integer, CultureInfo.InvariantCulture, out windowsBytes) ||
                    Math.Abs(systemBytesActual - systemBytes) > allowedDifference || windowsBytes < 20480L * mb)
                    return "The MBR system/Windows partition sizes are incorrect.";
            }
            return null;
        }

        private string BuildPartitionInitializationConfirmation(DiskInitializationTarget target, int layoutIndex, int systemSizeMB)
        {
            string identity = string.Format(CultureInfo.InvariantCulture,
                T("대상: Disk {0}\n모델/장치명: {1}\n용량: {2:N1} GB\n버스: {3}\n고유 ID: {4}\n현재 파티션 구조: {5}\n현재 볼륨/드라이브: {6}\n기존 파티션 수: {7}\n새 프리셋 구조: {8}\n시스템/ESP 크기: {9} MB{10}",
                  "Target: Disk {0}\nModel/device name: {1}\nCapacity: {2:N1} GB\nBus: {3}\nUnique ID: {4}\nCurrent partition structure: {5}\nCurrent volumes/drives: {6}\nExisting partitions: {7}\nNew preset structure: {8}\nSystem/ESP size: {9} MB{10}"),
                target.DiskNumber, target.Model, target.SizeBytes / (1024.0 * 1024.0 * 1024.0), target.BusType,
                target.UniqueId, target.PartitionStyle,
                string.IsNullOrWhiteSpace(target.DriveSummary)
                    ? (string.IsNullOrWhiteSpace(target.PartitionInventoryError)
                        ? T("드라이브 문자 없음", "No drive letters assigned")
                        : T("확인 불가", "unavailable"))
                    : target.DriveSummary,
                target.PartitionCount,
                GetPartitionInitializationPresetDescription(layoutIndex, currentLang == "en"),
                systemSizeMB,
                IsGptPartitionInitializationPreset(layoutIndex)
                    ? T(" + 미포맷 MSR 16 MB", " + unformatted 16 MB MSR")
                    : T(" + 활성 NTFS 시스템 파티션", " + active NTFS system partition"));
            if (target.IsExternal) {
                return identity + "\n\n" + T(
                    "외장/USB 디스크 확인: 선택한 장치의 모든 기존 파티션이 제거되고 데이터에 접근할 수 없게 됩니다. DiskPart clean은 데이터를 안전하게 덮어쓰지 않아 일부 내용은 복구 가능할 수 있습니다. 다른 내부 디스크는 대상이 아닙니다. 실제 장치 모델·버스·용량과 백업을 확인했습니까?",
                    "EXTERNAL/USB DISK: Every existing partition on this device will be removed and data may become inaccessible. DiskPart clean does not securely overwrite data; some contents may remain recoverable. No other internal disk is targeted. Have you verified the device, bus, capacity, and backup?");
            }
            return identity + "\n\n" + T(
                "경고: 선택한 디스크의 기존 파티션이 모두 제거되고 데이터에 접근할 수 없게 됩니다. DiskPart clean은 모든 데이터 영역을 덮어쓰지 않으므로 일부 내용이 복구 가능할 수 있으며, 보안 삭제가 아닙니다. 백업을 확인했습니까?",
                "WARNING: Every existing partition on this disk will be removed and data may become inaccessible. DiskPart clean does not overwrite all data areas, so some contents may remain recoverable; it is not a secure erase. Have you verified your backup?");
        }

        private void ExecutePartitionInitialization()
        {
            if (isTaskRunning) return;
            PartitionInitializationChoice choice = cmbPartitionInitDisk.SelectedItem as PartitionInitializationChoice;
            DiskInitializationTarget selected = choice == null ? null : choice.Target;
            PartitionInitializationNumberChoice selectedNumber =
                cmbPartitionInitTargetNumber.SelectedItem as PartitionInitializationNumberChoice;
            if (selected == null || selectedNumber == null || selectedNumber.DiskNumber != selected.DiskNumber) {
                lblPartitionInitStatus.Text = T("대상 번호 선택이 디스크 목록과 일치하지 않습니다. 목록을 새로고침한 뒤 대상을 다시 선택하세요.",
                    "The target number does not match the disk selection. Refresh the inventory and select the target again.");
                lblPartitionInitStatus.ForeColor = GetPartitionInitializationStatusColor(Color.OrangeRed);
                return;
            }
            int layoutIndex = cmbPartitionInitLayout.SelectedIndex;
            int systemSizeMB = Decimal.ToInt32(numPartitionInitSize.Value);
            bool allowExternal = chkPartitionInitAllowExternal.Checked;
            string error = GetPartitionInitializationValidationError(selected, layoutIndex, systemSizeMB, allowExternal);
            if (!string.IsNullOrEmpty(error)) {
                lblPartitionInitStatus.Text = GetPartitionInitializationValidationMessage(error);
                lblPartitionInitStatus.ForeColor = GetPartitionInitializationStatusColor(Color.OrangeRed);
                return;
            }
            SetTaskRunningState(true, null);
            btnPartitionInitExecute.Enabled = false;
            btnPartitionInitRefresh.Enabled = false;
            cmbPartitionInitDisk.Enabled = false;
            cmbPartitionInitTargetNumber.Enabled = false;
            cmbPartitionInitLayout.Enabled = false;
            numPartitionInitSize.Enabled = false;
            lblPartitionInitStatus.Text = T("최종 확인 전에 디스크 번호·장치·상태·모든 파티션을 다시 조회하고 있습니다...",
                "Rechecking disk number, physical device, state, and all partitions before final confirmation...");
            lblPartitionInitStatus.ForeColor = GetPartitionInitializationStatusColor(Color.DarkOrange);
            ThreadPool.QueueUserWorkItem(state => {
                DiskInitializationTarget refreshed = null;
                string preflightError = null;
                try {
                    List<DiskInitializationTarget> disks = GetDiskInitializationTargets();
                    refreshed = disks.FirstOrDefault(disk => disk.DiskNumber == selected.DiskNumber);
                    if (!AreSameDiskInitializationSnapshot(selected, refreshed))
                        preflightError = "The selected disk identity, state, or partition inventory changed.";
                    else
                        preflightError = GetPartitionInitializationValidationError(refreshed, layoutIndex, systemSizeMB, allowExternal);
                } catch (Exception ex) { preflightError = ex.Message; }
                DiskInitializationTarget latest = refreshed;
                string latestError = preflightError;
                SafeUiInvoke(() => {
                    if (!string.IsNullOrEmpty(latestError)) {
                        SetTaskRunningState(false, null);
                        btnPartitionInitRefresh.Enabled = true;
                        cmbPartitionInitDisk.Enabled = true;
                        cmbPartitionInitTargetNumber.Enabled = true;
                        cmbPartitionInitLayout.Enabled = true;
                        numPartitionInitSize.Enabled = true;
                        UpdatePartitionInitializationState();
                        lblPartitionInitStatus.Text = T("디스크가 변경되었거나 안전 재검사에 실패했습니다. 아무 명령도 실행하지 않았습니다. 목록을 재조회하세요: ",
                            "The disk changed or the safety re-check failed. No command was run; refresh the inventory: ") + latestError;
                        lblPartitionInitStatus.ForeColor = GetPartitionInitializationStatusColor(Color.OrangeRed);
                        return;
                    }
                    DialogResult confirmation = MessageBox.Show(this,
                        BuildPartitionInitializationConfirmation(latest, layoutIndex, systemSizeMB),
                        latest.IsExternal
                            ? T("외장 디스크 전체 데이터 삭제 최종 확인", "Final confirmation: erase external disk")
                            : T("디스크 전체 데이터 삭제 최종 확인", "Final confirmation: erase all disk data"),
                        MessageBoxButtons.OKCancel, MessageBoxIcon.Warning);
                    if (confirmation != DialogResult.OK) {
                        SetTaskRunningState(false, null);
                        btnPartitionInitRefresh.Enabled = true;
                        cmbPartitionInitDisk.Enabled = true;
                        cmbPartitionInitTargetNumber.Enabled = true;
                        cmbPartitionInitLayout.Enabled = true;
                        numPartitionInitSize.Enabled = true;
                        UpdatePartitionInitializationState();
                        lblPartitionInitStatus.Text = T("사용자가 최종 확인을 취소했습니다. DiskPart는 실행되지 않았고 변경 사항은 없습니다.",
                            "Final confirmation was canceled. DiskPart was not run and no changes were made.");
                        lblPartitionInitStatus.ForeColor = GetPartitionInitializationStatusColor(Color.DarkOrange);
                        txtPartitionInitLog.AppendText(lblPartitionInitStatus.Text + Environment.NewLine);
                        return;
                    }
                    BeginPartitionInitializationExecution(latest, layoutIndex, systemSizeMB, allowExternal);
                });
            });
        }

        private void BeginPartitionInitializationExecution(DiskInitializationTarget confirmedTarget, int layoutIndex,
            int systemSizeMB, bool allowExternal)
        {
            if (isWinPe) {
                SetWinPeRecoveryLogDestination("partition-initialize", AppDomain.CurrentDomain.BaseDirectory,
                    confirmedTarget.ToDisplayString(true), "DiskPart");
                AppendWinPeRecoveryLog("Disk inventory confirmed before execution: " + confirmedTarget.ToDisplayString(true) +
                    "; fingerprint=" + (confirmedTarget.PartitionFingerprint ?? ""));
            }
            SetTaskRunningState(true, null);
            btnPartitionInitRefresh.Enabled = false;
            btnPartitionInitExecute.Enabled = false;
            cmbPartitionInitDisk.Enabled = false;
            cmbPartitionInitTargetNumber.Enabled = false;
            cmbPartitionInitLayout.Enabled = false;
            numPartitionInitSize.Enabled = false;
            lblPartitionInitStatus.Text = T("최종 디스크 재검사 중입니다. DiskPart 실행 중에는 안전을 위해 중단할 수 없습니다.",
                "Performing the final disk re-check. DiskPart cannot be safely interrupted once it starts.");
            lblPartitionInitStatus.ForeColor = GetPartitionInitializationStatusColor(Color.DarkOrange);
            string script = BuildPartitionInitializationDiskPartScript(confirmedTarget, layoutIndex, systemSizeMB, allowExternal);
            if (isWinPe) AppendWinPeRecoveryLog("DISKPART SCRIPT:\r\n" + script);
            txtPartitionInitLog.AppendText(string.Format(T("Disk {0} 초기화 시작 · {1} · {2:N1} GB. 기존 파티션이 제거되며 DiskPart clean은 보안 삭제가 아닙니다.\r\n",
                "Starting initialization of Disk {0} · {1} · {2:N1} GB. Existing partitions will be removed; DiskPart clean is not a secure erase.\r\n"),
                confirmedTarget.DiskNumber, confirmedTarget.Model,
                confirmedTarget.SizeBytes / (1024.0 * 1024.0 * 1024.0)));
            ThreadPool.QueueUserWorkItem(state => {
                string output = "";
                string operationError = null;
                bool verified = false;
                try {
                    List<DiskInitializationTarget> disks = GetDiskInitializationTargets();
                    DiskInitializationTarget immediatelyBefore = disks.FirstOrDefault(disk => disk.DiskNumber == confirmedTarget.DiskNumber);
                    if (!AreSameDiskInitializationSnapshot(confirmedTarget, immediatelyBefore))
                        throw new InvalidOperationException("The selected disk or its partition list changed after confirmation; DiskPart was not started.");
                    string eligibilityError = GetPartitionInitializationValidationError(immediatelyBefore, layoutIndex,
                        systemSizeMB, allowExternal);
                    if (!string.IsNullOrEmpty(eligibilityError))
                        throw new InvalidOperationException("The selected disk no longer passes safety checks: " + eligibilityError);
                    if (isWinPe) AppendWinPeRecoveryLog("Final disk re-check passed immediately before DiskPart: " + immediatelyBefore.ToDisplayString(true));

                    string scriptPath = Path.Combine(Path.GetTempPath(), "WimSplitter_DiskInit_" + Guid.NewGuid().ToString("N") + ".txt");
                    try {
                        using (FileStream stream = new FileStream(scriptPath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                            byte[] bytes = Encoding.ASCII.GetBytes(script);
                            stream.Write(bytes, 0, bytes.Length);
                        }
                        StringBuilder stdout = new StringBuilder();
                        StringBuilder stderr = new StringBuilder();
                        object outputLock = new object();
                        ProcessStartInfo psi = new ProcessStartInfo {
                            FileName = Path.Combine(Environment.SystemDirectory, "diskpart.exe"),
                            Arguments = "/s \"" + scriptPath + "\"",
                            UseShellExecute = false,
                            RedirectStandardOutput = true,
                            RedirectStandardError = true,
                            StandardOutputEncoding = Encoding.Default,
                            StandardErrorEncoding = Encoding.Default,
                            CreateNoWindow = true
                        };
                        using (Process process = new Process { StartInfo = psi }) {
                            process.OutputDataReceived += (sender, e) => {
                                if (e.Data != null) lock (outputLock) stdout.AppendLine(e.Data);
                            };
                            process.ErrorDataReceived += (sender, e) => {
                                if (e.Data != null) lock (outputLock) stderr.AppendLine(e.Data);
                            };
                            if (!process.Start()) throw new InvalidOperationException("DiskPart could not be started.");
                            process.BeginOutputReadLine();
                            process.BeginErrorReadLine();
                            process.WaitForExit();
                            process.WaitForExit();
                            lock (outputLock) {
                                output = stdout.ToString();
                                if (stderr.Length > 0) output += Environment.NewLine + stderr.ToString();
                            }
                            if (isWinPe) AppendWinPeRecoveryLog("DISKPART OUTPUT:\r\n" + output);
                            if (process.ExitCode != 0)
                                throw new InvalidOperationException("DiskPart exited with code " + process.ExitCode.ToString(CultureInfo.InvariantCulture) + ".");
                        }
                    } finally {
                        try { if (File.Exists(scriptPath)) File.Delete(scriptPath); } catch { }
                    }

                    List<DiskInitializationTarget> afterDisks = GetDiskInitializationTargets();
                    DiskInitializationTarget after = afterDisks.FirstOrDefault(disk => disk.DiskNumber == confirmedTarget.DiskNumber);
                    string postconditionError = GetPartitionInitializationPostconditionError(confirmedTarget, after, layoutIndex, systemSizeMB);
                    if (!string.IsNullOrEmpty(postconditionError))
                        throw new InvalidOperationException("DiskPart completed but the expected layout could not be verified: " + postconditionError);
                    verified = true;
                } catch (Exception ex) {
                    operationError = ex.Message;
                }
                if (isWinPe) AppendWinPeRecoveryLog("PARTITION INITIALIZATION RESULT: " +
                    (verified ? "succeeded and layout verified" : "failed; disk may be partially changed") +
                    "; Error=" + (operationError ?? ""));
                string finalOutput = output;
                string finalError = operationError;
                bool finalVerified = verified;
                SafeUiInvoke(() => {
                    SetTaskRunningState(false, null);
                    btnPartitionInitRefresh.Enabled = true;
                    cmbPartitionInitDisk.Enabled = true;
                    cmbPartitionInitTargetNumber.Enabled = true;
                    cmbPartitionInitLayout.Enabled = true;
                    numPartitionInitSize.Enabled = true;
                    txtPartitionInitLog.AppendText(string.IsNullOrWhiteSpace(finalOutput)
                        ? T("(DiskPart 출력 없음)\r\n", "(No DiskPart output)\r\n")
                        : finalOutput + Environment.NewLine);
                    if (finalVerified) {
                        lblPartitionInitStatus.Text = T("완료: GPT/MBR 파티션, 파일시스템 및 역할을 재조회해 검증했습니다. Windows 파티션에는 드라이브 문자를 자동 할당하지 않았습니다.",
                            "Complete: the GPT/MBR partitions, file systems, and roles were re-queried and verified. No drive letters were assigned automatically.");
                        lblPartitionInitStatus.ForeColor = GetPartitionInitializationStatusColor(Color.DarkGreen);
                        txtPartitionInitLog.AppendText(lblPartitionInitStatus.Text + Environment.NewLine);
                    } else {
                        lblPartitionInitStatus.Text = T("실패: 디스크 구성이 일부 변경되었을 수 있습니다. 자동 재시도하지 않았습니다. 디스크 관리에서 상태를 확인하세요. 오류: ",
                            "Failed: the disk may be partially changed. No automatic retry was made. Inspect it in Disk Management. Error: ") +
                            (string.IsNullOrWhiteSpace(finalError) ? T("알 수 없는 검증 오류", "unknown verification error") : finalError);
                        lblPartitionInitStatus.ForeColor = GetPartitionInitializationStatusColor(Color.OrangeRed);
                        txtPartitionInitLog.AppendText(lblPartitionInitStatus.Text + Environment.NewLine);
                        MessageBox.Show(this, lblPartitionInitStatus.Text, T("초기화 실패 - 수동 확인 필요", "Initialization failed - inspect disk manually"),
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    RefreshPartitionInitializationInventory();
                });
            });
        }

        private bool IsReadOnlyDrive(string dir)
        {
            try {
                string root = Path.GetPathRoot(dir);
                if (string.IsNullOrEmpty(root)) return false;
                return new DriveInfo(root).DriveType == DriveType.CDRom;
            } catch {
                return false;
            }
        }

        private static List<MountedWimInfo> ParseMountedWimInfo(string output)
        {
            List<MountedWimInfo> mountedImages = new List<MountedWimInfo>();
            MountedWimInfo current = null;
            foreach (string rawLine in (output ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) {
                string line = rawLine.Trim();
                int separator = line.IndexOf(':');
                if (separator <= 0) continue;
                string key = line.Substring(0, separator).Trim();
                string value = line.Substring(separator + 1).Trim();
                string normalizedKey = key.ToLowerInvariant();

                if (normalizedKey == "mount dir" || normalizedKey == "mount directory" ||
                    key == "탑재 디렉터리" || key == "마운트 디렉터리" || key == "탑재 폴더") {
                    if (current != null) mountedImages.Add(current);
                    current = new MountedWimInfo { MountDirectory = value };
                } else if (current != null &&
                    (normalizedKey == "image file" || key == "이미지 파일")) {
                    current.ImageFile = value;
                } else if (current != null &&
                    (normalizedKey == "image index" || normalizedKey == "index" || key == "이미지 인덱스" || key == "인덱스")) {
                    current.ImageIndex = value;
                } else if (current != null &&
                    (normalizedKey == "mounted read/write" || normalizedKey == "read/write" ||
                     key == "탑재된 읽기/쓰기" || key == "읽기/쓰기")) {
                    current.ReadWrite = value;
                } else if (current != null && (normalizedKey == "status" || key == "상태")) {
                    current.Status = value;
                }
            }
            if (current != null) mountedImages.Add(current);
            return mountedImages;
        }

        private void RefreshMountedWimStatus()
        {
            if (isTaskRunning) {
                MessageBox.Show(T("다른 작업이 진행 중일 때는 상태를 조회할 수 없습니다.", "Mount status cannot be queried while another operation is running."),
                    T("안내", "Info"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            btnMntStatus.Enabled = false;
            txtMntLog.AppendText(T("읽기 전용 DISM 마운트 상태를 조회합니다...\r\n", "Querying read-only DISM mount status...\r\n"));
            ThreadPool.QueueUserWorkItem(state => {
                List<MountedWimInfo> mountedImages = new List<MountedWimInfo>();
                string output = "";
                string error = null;
                int exitCode = -1;
                try {
                    ProcessStartInfo psi = new ProcessStartInfo {
                        FileName = "dism.exe",
                        Arguments = "/Get-MountedWimInfo",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.Default,
                        StandardErrorEncoding = Encoding.Default,
                        CreateNoWindow = true
                    };
                    string standardOutput;
                    string standardError;
                    exitCode = RunProcessAndCapture(psi, out standardOutput, out standardError);
                    output = standardOutput ?? "";
                    if (!string.IsNullOrWhiteSpace(standardError)) {
                        output += (output.Length == 0 ? "" : Environment.NewLine) + standardError;
                    }
                    if (exitCode == 0) {
                        mountedImages = ParseMountedWimInfo(output);
                    } else {
                        error = string.Format(T("DISM이 상태 조회에 실패했습니다 (ExitCode: {0}).", "DISM failed to query mount status (ExitCode: {0})."), exitCode);
                    }
                } catch (Exception ex) {
                    error = ex.Message;
                }

                SafeUiInvoke(() => {
                    btnMntStatus.Enabled = !isTaskRunning;
                    txtMntLog.AppendText(string.Format(T("마운트 상태 조회 완료: {0}개 항목, ExitCode {1}\r\n", "Mount status query complete: {0} item(s), ExitCode {1}\r\n"),
                        mountedImages.Count, exitCode));
                    if (!string.IsNullOrWhiteSpace(error)) txtMntLog.AppendText(T("상태 조회 오류: ", "Status query error: ") + error + "\r\n");
                    if (!string.IsNullOrWhiteSpace(output)) txtMntLog.AppendText(output.TrimEnd() + "\r\n");
                    ShowMountedWimStatus(mountedImages, output, error);
                });
            });
        }

        private void ShowMountedWimStatus(List<MountedWimInfo> mountedImages, string rawOutput, string error)
        {
            Form statusForm = new Form {
                Text = T("DISM 마운트 상태 (읽기 전용)", "DISM mounted-image status (read-only)"),
                Size = new Size(760, 455),
                StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false,
                MaximizeBox = true
            };
            Label summary = new Label {
                Location = new Point(12, 12),
                Size = new Size(720, 30),
                Text = string.IsNullOrWhiteSpace(error)
                    ? (mountedImages.Count == 0
                        ? T("현재 DISM 출력에서 마운트된 이미지 항목을 찾지 못했습니다. 원본 출력을 확인하세요.", "No mounted image records were parsed; review the raw DISM output.")
                        : string.Format(T("DISM에서 {0}개의 마운트 항목을 읽었습니다. 조회는 읽기 전용이며 이미지를 변경하지 않았습니다.",
                            "Read {0} mounted-image record(s). This query is read-only and did not modify images."), mountedImages.Count))
                    : T("마운트 상태 조회 실패: ", "Mount status query failed: ") + error,
                ForeColor = string.IsNullOrWhiteSpace(error) ? Color.DarkSlateGray : Color.DarkRed
            };
            ListView list = new ListView {
                Location = new Point(12, 46),
                Size = new Size(720, 195),
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                HideSelection = false
            };
            list.Columns.Add(T("마운트 폴더", "Mount directory"), 190);
            list.Columns.Add(T("이미지 파일", "Image file"), 260);
            list.Columns.Add("Index", 55);
            list.Columns.Add(T("읽기/쓰기", "Read/Write"), 85);
            list.Columns.Add(T("상태", "Status"), 90);
            string currentMountDirectory = "";
            try { currentMountDirectory = Path.GetFullPath(txtMntDir.Text.Trim()).TrimEnd('\\', '/'); } catch { }
            foreach (MountedWimInfo image in mountedImages) {
                ListViewItem item = new ListViewItem(new[] {
                    image.MountDirectory ?? "",
                    image.ImageFile ?? "",
                    image.ImageIndex ?? "",
                    image.ReadWrite ?? "",
                    image.Status ?? ""
                });
                list.Items.Add(item);
                string candidate = "";
                try { candidate = Path.GetFullPath(image.MountDirectory ?? "").TrimEnd('\\', '/'); } catch { }
                if (!string.IsNullOrEmpty(candidate) &&
                    string.Equals(candidate, currentMountDirectory, StringComparison.OrdinalIgnoreCase)) {
                    item.Selected = true;
                    item.Focused = true;
                }
            }
            Label rawLabel = new Label {
                Location = new Point(12, 250),
                Size = new Size(720, 20),
                Text = T("DISM 원본 출력 (진단용)", "Raw DISM output (diagnostics)")
            };
            TextBox rawText = new TextBox {
                Location = new Point(12, 272),
                Size = new Size(720, 132),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                Text = (rawOutput ?? "").Trim()
            };
            Button close = new Button {
                Location = new Point(632, 410),
                Size = new Size(100, 28),
                Text = T("닫기", "Close"),
                DialogResult = DialogResult.OK
            };
            statusForm.Controls.Add(summary);
            statusForm.Controls.Add(list);
            statusForm.Controls.Add(rawLabel);
            statusForm.Controls.Add(rawText);
            statusForm.Controls.Add(close);
            statusForm.AcceptButton = close;
            ApplyThemeToForm(statusForm);
            statusForm.ShowDialog(this);
        }

        private string GetWritableOutDir(string preferredDir)
        {
            if (!string.IsNullOrEmpty(preferredDir) && !IsReadOnlyDrive(preferredDir)) {
                return preferredDir;
            }
            return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        }

        private void AutoSetConvertOutPath(string srcPath)
        {
            string dir = GetWritableOutDir(Path.GetDirectoryName(srcPath));
            string name = Path.GetFileNameWithoutExtension(srcPath);
            int mode = cmbConvMode.SelectedIndex;
            if (mode == 0) {
                txtConvOut.Text = Path.Combine(dir, name + "_converted.esd");
            } else if (mode == 1) {
                txtConvOut.Text = Path.Combine(dir, name + "_converted.wim");
            } else {
                string ext = Path.GetExtension(srcPath);
                txtConvOut.Text = Path.Combine(dir, name + "_extracted" + ext);
            }
        }

        private void ScheduleConvertImageIndexLoad()
        {
            convImageLoadVersion++;
            convImageSelectionReady = false;
            loadedConvImagePath = null;
            preferredConvIndex = null;
            cmbConvIndex.Items.Clear();
            cmbConvIndex.Enabled = false;
            btnConvStart.Enabled = false;
            bool sourceExists = File.Exists(txtConvSrc.Text.Trim());
            btnConvReloadIndexes.Enabled = sourceExists;
            convImageLoadTimer.Stop();
            if (sourceExists) {
                lblIndexHint.Text = T("원본이 변경되었습니다. Index 조회를 예약했습니다...", "Source changed; index lookup is scheduled...");
                convImageLoadTimer.Start();
            } else {
                lblIndexHint.Text = T("유효한 WIM/ESD 원본을 선택하세요.", "Select a valid WIM/ESD source.");
            }
        }

        private void BeginConvertImageIndexLoad()
        {
            convImageLoadTimer.Stop();
            int requestVersion = ++convImageLoadVersion;
            convImageSelectionReady = false;
            loadedConvImagePath = null;
            cmbConvIndex.Items.Clear();
            cmbConvIndex.Enabled = false;
            btnConvStart.Enabled = false;
            string requestedText = txtConvSrc.Text.Trim();
            string requestedPath;
            btnConvReloadIndexes.Enabled = File.Exists(requestedText);
            if (!File.Exists(requestedText)) {
                lblIndexHint.Text = T("먼저 유효한 WIM/ESD 원본을 선택하세요.", "Select a valid WIM/ESD source first.");
                return;
            }
            try {
                requestedPath = Path.GetFullPath(requestedText);
            } catch (Exception ex) {
                lblIndexHint.Text = T("이미지 경로가 올바르지 않습니다: ", "Invalid image path: ") + ex.Message;
                return;
            }
            string preferredIndex = preferredConvIndex;
            preferredConvIndex = null;
            lblIndexHint.Text = T("이미지 Index 조회 중...", "Loading image indexes...");
            QueryWimImageIndexesAsync(requestedPath, (images, loadError) => {
                if (IsDisposed || requestVersion != convImageLoadVersion ||
                    !string.Equals(requestedText, txtConvSrc.Text.Trim(), StringComparison.OrdinalIgnoreCase)) return;
                if (loadError != null) {
                    lblIndexHint.Text = T("목록 조회 실패: ", "Index lookup failed: ") + loadError;
                    return;
                }
                cmbConvIndex.Items.Clear();
                cmbConvIndex.Items.Add(new WimImageIndexInfo {
                    IsAll = true,
                    Name = T("모든 이미지 인덱스 (all)", "All image indexes (all)")
                });
                foreach (WimImageIndexInfo image in images) cmbConvIndex.Items.Add(image);
                cmbConvIndex.SelectedIndex = -1;
                cmbConvIndex.Enabled = true;
                convImageSelectionReady = true;
                loadedConvImagePath = requestedPath;
                if (!string.IsNullOrEmpty(preferredIndex)) {
                    for (int i = 1; i < cmbConvIndex.Items.Count; i++) {
                        WimImageIndexInfo image = cmbConvIndex.Items[i] as WimImageIndexInfo;
                        if (image != null && image.Index.ToString(CultureInfo.InvariantCulture) == preferredIndex) {
                            cmbConvIndex.SelectedIndex = i;
                            break;
                        }
                    }
                }
                lblIndexHint.Text = string.Format(T("{0}개 Index를 조회했습니다. 단일 작업은 항목을 선택하세요.", "Loaded {0} indexes. Select an entry before running a single-index task."), images.Count);
                UpdateConvertStartEnabled();
            });
        }

        private bool TryGetConvertIndex(out string commandIndex)
        {
            commandIndex = null;
            string currentPath;
            try {
                currentPath = Path.GetFullPath(txtConvSrc.Text.Trim());
            } catch {
                return false;
            }
            WimImageIndexInfo selected = cmbConvIndex == null ? null : cmbConvIndex.SelectedItem as WimImageIndexInfo;
            return TryGetValidatedImageIndex(convImageSelectionReady, loadedConvImagePath, currentPath, selected, true, out commandIndex);
        }

        private static bool TryGetValidatedImageIndex(bool selectionReady, string loadedImagePath, string currentImagePath,
            WimImageIndexInfo selectedImage, bool allowAll, out string commandIndex)
        {
            commandIndex = null;
            if (!selectionReady || selectedImage == null || string.IsNullOrEmpty(loadedImagePath) ||
                !string.Equals(loadedImagePath, currentImagePath, StringComparison.OrdinalIgnoreCase)) return false;
            if (selectedImage.IsAll && !allowAll) return false;
            if (!selectedImage.IsAll && selectedImage.Index <= 0) return false;
            commandIndex = selectedImage.ToCommandValue();
            return true;
        }

        private static ApplyReturnState CreateApplyReturnState(string sourcePath, string loadedImagePath,
            long loadedImageLength, DateTime loadedImageLastWriteUtc, bool selectionReady, WimImageIndexInfo selectedImage)
        {
            string fullSourcePath;
            string commandIndex;
            if (loadedImageLength <= 0 || loadedImageLastWriteUtc == DateTime.MinValue ||
                !TryResolveFullPath(sourcePath, out fullSourcePath) ||
                !TryGetValidatedImageIndex(selectionReady, loadedImagePath, fullSourcePath, selectedImage, false, out commandIndex)) {
                return null;
            }
            int imageIndex;
            if (!int.TryParse(commandIndex, NumberStyles.Integer, CultureInfo.InvariantCulture, out imageIndex) || imageIndex <= 0)
                return null;
            try {
                FileInfo source = new FileInfo(fullSourcePath);
                if (!source.Exists || source.Length != loadedImageLength ||
                    source.LastWriteTimeUtc != loadedImageLastWriteUtc) return null;
                return new ApplyReturnState {
                    SourcePath = fullSourcePath,
                    SourceLength = loadedImageLength,
                    SourceLastWriteUtc = loadedImageLastWriteUtc,
                    ImageIndex = imageIndex
                };
            } catch {
                return null;
            }
        }

        private static bool IsApplyReturnSourceUnchanged(ApplyReturnState state, string sourcePath)
        {
            if (state == null || state.ImageIndex <= 0 || state.SourceLength <= 0 ||
                string.IsNullOrWhiteSpace(state.SourcePath)) return false;
            string fullSourcePath;
            if (!TryResolveFullPath(sourcePath, out fullSourcePath) ||
                !string.Equals(state.SourcePath, fullSourcePath, StringComparison.OrdinalIgnoreCase)) return false;
            try {
                FileInfo source = new FileInfo(fullSourcePath);
                return source.Exists && source.Length == state.SourceLength &&
                    source.LastWriteTimeUtc == state.SourceLastWriteUtc;
            } catch {
                return false;
            }
        }

        private static int FindRestorableApplyReturnIndex(ApplyReturnState state, string sourcePath,
            IEnumerable<WimImageIndexInfo> images)
        {
            if (!IsApplyReturnSourceUnchanged(state, sourcePath) || images == null) return -1;
            return images.Any(image => image != null && !image.IsAll && image.Index == state.ImageIndex)
                ? state.ImageIndex : -1;
        }

        private static bool CanStartPartitionInitializationHandoff(bool handoffStarted, bool applyFormDisposed)
        {
            return !handoffStarted && !applyFormDisposed;
        }

        private static bool TryResolveFullPath(string path, out string fullPath)
        {
            fullPath = null;
            if (string.IsNullOrWhiteSpace(path)) return false;
            try {
                fullPath = Path.GetFullPath(path.Trim());
                return true;
            } catch {
                return false;
            }
        }

        private void UpdateConvertStartEnabled()
        {
            string ignored;
            if (btnConvStart != null) btnConvStart.Enabled = !isTaskRunning && TryGetConvertIndex(out ignored);
        }

        private void ScheduleMountImageIndexLoad()
        {
            mntImageLoadVersion++;
            mntImageSelectionReady = false;
            loadedMntImagePath = null;
            cmbMntIndex.Items.Clear();
            cmbMntIndex.Enabled = false;
            btnMountImg.Enabled = false;
            bool sourceExists = File.Exists(txtMntWim.Text.Trim());
            btnMntReloadIndexes.Enabled = sourceExists;
            mntImageLoadTimer.Stop();
            if (sourceExists) {
                lblMntIndexStatus.Text = T("원본이 변경되었습니다. Index 조회를 예약했습니다...", "Source changed; index lookup is scheduled...");
                mntImageLoadTimer.Start();
            } else {
                lblMntIndexStatus.Text = T("유효한 WIM 원본을 선택하세요.", "Select a valid WIM source.");
            }
        }

        private void BeginMountImageIndexLoad()
        {
            mntImageLoadTimer.Stop();
            int requestVersion = ++mntImageLoadVersion;
            mntImageSelectionReady = false;
            loadedMntImagePath = null;
            cmbMntIndex.Items.Clear();
            cmbMntIndex.Enabled = false;
            btnMountImg.Enabled = false;
            string requestedText = txtMntWim.Text.Trim();
            btnMntReloadIndexes.Enabled = File.Exists(requestedText);
            if (!File.Exists(requestedText)) {
                lblMntIndexStatus.Text = T("먼저 유효한 WIM 파일을 선택하세요.", "Select a valid WIM file first.");
                return;
            }
            string requestedPath;
            try {
                requestedPath = Path.GetFullPath(requestedText);
            } catch (Exception ex) {
                lblMntIndexStatus.Text = T("이미지 경로가 올바르지 않습니다: ", "Invalid image path: ") + ex.Message;
                return;
            }
            lblMntIndexStatus.Text = T("이미지 Index 조회 중...", "Loading image indexes...");
            QueryWimImageIndexesAsync(requestedPath, (images, loadError) => {
                if (IsDisposed || requestVersion != mntImageLoadVersion ||
                    !string.Equals(requestedText, txtMntWim.Text.Trim(), StringComparison.OrdinalIgnoreCase)) return;
                if (loadError != null) {
                    lblMntIndexStatus.Text = T("목록 조회 실패: ", "Index lookup failed: ") + loadError;
                    return;
                }
                foreach (WimImageIndexInfo image in images) cmbMntIndex.Items.Add(image);
                cmbMntIndex.SelectedIndex = -1;
                cmbMntIndex.Enabled = true;
                mntImageSelectionReady = true;
                loadedMntImagePath = requestedPath;
                lblMntIndexStatus.Text = string.Format(T("{0}개 Index를 조회했습니다. 마운트할 항목을 선택하세요.", "Loaded {0} indexes. Select one to mount."), images.Count);
                UpdateMountEnabled();
            });
        }

        private bool TryGetMountIndex(out int index)
        {
            index = 0;
            string currentPath;
            try {
                currentPath = Path.GetFullPath(txtMntWim.Text.Trim());
            } catch {
                return false;
            }
            WimImageIndexInfo selected = cmbMntIndex == null ? null : cmbMntIndex.SelectedItem as WimImageIndexInfo;
            string commandIndex;
            if (!TryGetValidatedImageIndex(mntImageSelectionReady, loadedMntImagePath, currentPath, selected, false, out commandIndex) ||
                !int.TryParse(commandIndex, NumberStyles.None, CultureInfo.InvariantCulture, out index)) return false;
            return true;
        }

        private void UpdateMountEnabled()
        {
            int ignored;
            if (btnMountImg != null) btnMountImg.Enabled = !isTaskRunning && TryGetMountIndex(out ignored);
        }

        private void SetMergePathsFromSwm(string swmPath)
        {
            txtMergeSwm.Text = swmPath;
            string dir = Path.GetDirectoryName(swmPath);
            string fileName = Path.GetFileNameWithoutExtension(swmPath);
            if (fileName.EndsWith("1", StringComparison.OrdinalIgnoreCase)) {
                fileName = fileName.Substring(0, fileName.Length - 1);
            }
            txtMergeOutWim.Text = Path.Combine(dir, fileName + "_merged.wim");
        }

        private void ToggleTheme()
        {
            isDarkMode = !isDarkMode;
            if (isDarkMode) {
                btnThemeToggle.Text = "☀️ 라이트 모드";
                this.BackColor = darkBg;
                this.ForeColor = darkText;
                headerPanel.BackColor = darkCard;
            } else {
                btnThemeToggle.Text = "🌙 다크 모드";
                this.BackColor = lightBg;
                this.ForeColor = lightText;
                headerPanel.BackColor = Color.FromArgb(230, 230, 230);
            }
            ApplyThemeRecursive(this);
            ApplyMainFooterTheme();
            tabControl.Invalidate();
            UpdatePreview();
        }

        protected override void OnSystemColorsChanged(EventArgs e)
        {
            base.OnSystemColorsChanged(e);
            if (tabControl != null) tabControl.Invalidate();
            ApplyMainFooterTheme();
        }

        private string T(string ko, string en)
        {
            return (currentLang == "en") ? en : ko;
        }

        private void ApplyThemeToForm(Form f)
        {
            if (f == null) return;
            PrepareResponsiveForm(f);
            f.BackColor = isDarkMode ? darkBg : lightBg;
            f.ForeColor = isDarkMode ? darkText : lightText;
            ApplyThemeRecursive(f);
        }

        private static MainTabPalette GetMainTabPalette(int tabIndex, bool selected, bool darkMode, bool highContrast)
        {
            if (highContrast) {
                return new MainTabPalette {
                    BackColor = selected ? SystemColors.Highlight : SystemColors.Control,
                    ForeColor = selected ? SystemColors.HighlightText : SystemColors.ControlText,
                    BorderColor = selected ? SystemColors.Highlight : SystemColors.ControlDark
                };
            }

            Color[] palette = darkMode
                ? (selected ? darkTabSelected : darkTabUnselected)
                : (selected ? lightTabSelected : lightTabUnselected);
            int index = ((tabIndex % palette.Length) + palette.Length) % palette.Length;
            return new MainTabPalette {
                BackColor = palette[index],
                ForeColor = darkMode ? Color.White : Color.FromArgb(24, 28, 33),
                BorderColor = selected
                    ? (darkMode ? Color.FromArgb(151, 190, 225) : Color.FromArgb(76, 112, 150))
                    : (darkMode ? Color.FromArgb(105, 113, 121) : Color.FromArgb(205, 211, 218))
            };
        }

        private static void DrawMainTabItem(Graphics graphics, Rectangle bounds, string text, Font font,
            bool selected, bool focused, int tabIndex, bool darkMode, bool highContrast)
        {
            if (graphics == null || font == null || bounds.Width <= 0 || bounds.Height <= 0) return;
            MainTabPalette palette = GetMainTabPalette(tabIndex, selected, darkMode, highContrast);
            using (SolidBrush background = new SolidBrush(palette.BackColor))
                graphics.FillRectangle(background, bounds);
            if (bounds.Width > 1 && bounds.Height > 1) {
                using (Pen border = new Pen(palette.BorderColor, selected ? 2f : 1f))
                    graphics.DrawRectangle(border, bounds.Left, bounds.Top, bounds.Width - 1, bounds.Height - 1);
            }
            if (selected && bounds.Height >= 4) {
                using (SolidBrush marker = new SolidBrush(palette.BorderColor))
                    graphics.FillRectangle(marker, bounds.Left + 2, bounds.Bottom - 3, Math.Max(0, bounds.Width - 4), 2);
            }

            Rectangle textBounds = Rectangle.Inflate(bounds, -8, -2);
            TextRenderer.DrawText(graphics, text ?? "", font, textBounds, palette.ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            if (focused && textBounds.Width > 4 && textBounds.Height > 4) {
                ControlPaint.DrawFocusRectangle(graphics, Rectangle.Inflate(textBounds, -2, -2),
                    palette.ForeColor, palette.BackColor);
            }
        }

        private static void PrepareResponsiveForm(Form form)
        {
            if (form == null) return;
            Rectangle workArea = Screen.FromControl(form).WorkingArea;
            int availableWidth = Math.Max(320, workArea.Width - 24);
            int availableHeight = Math.Max(240, workArea.Height - 24);
            int contentWidth = 0;
            int contentHeight = 0;

            AdjustWrappedLabels(form);
            foreach (Control control in form.Controls) {
                if (control.Dock != DockStyle.None) continue;
                contentWidth = Math.Max(contentWidth, control.Right);
                contentHeight = Math.Max(contentHeight, control.Bottom);
            }

            form.AutoScroll = true;
            form.AutoScrollMinSize = new Size(contentWidth + 16, contentHeight + 16);
            form.MaximumSize = new Size(availableWidth, availableHeight);
            if (form.Width > availableWidth || form.Height > availableHeight) {
                form.Size = new Size(Math.Min(form.Width, availableWidth), Math.Min(form.Height, availableHeight));
            }
            form.MinimumSize = new Size(
                Math.Min(form.Width, Math.Min(480, availableWidth)),
                Math.Min(form.Height, Math.Min(320, availableHeight)));
            if (form.FormBorderStyle == FormBorderStyle.FixedDialog ||
                form.FormBorderStyle == FormBorderStyle.FixedSingle ||
                form.FormBorderStyle == FormBorderStyle.Fixed3D) {
                form.FormBorderStyle = FormBorderStyle.Sizable;
                form.MaximizeBox = true;
            }
        }

        private static void AdjustWrappedLabels(Control parent)
        {
            if (parent == null || parent.Controls.Count == 0) return;
            List<Control> children = new List<Control>();
            foreach (Control child in parent.Controls) children.Add(child);
            children.Sort(delegate(Control left, Control right) {
                int topOrder = left.Top.CompareTo(right.Top);
                return topOrder != 0 ? topOrder : left.Left.CompareTo(right.Left);
            });

            foreach (Control child in children) {
                Label label = child as Label;
                if (label != null && !label.AutoSize && label.Dock == DockStyle.None &&
                    !string.IsNullOrEmpty(label.Text) && label.Width > 0) {
                    Size measured = TextRenderer.MeasureText(label.Text, label.Font,
                        new Size(label.Width, 4096),
                        TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding);
                    int requiredHeight = measured.Height + 4;
                    if (requiredHeight > label.Height) {
                        int oldBottom = label.Bottom;
                        int delta = requiredHeight - label.Height;
                        label.Height = requiredHeight;
                        foreach (Control sibling in children) {
                            if (sibling == label || sibling.Dock != DockStyle.None || sibling.Top <= label.Top) continue;
                            bool belowLabel = sibling.Top >= oldBottom - 3;
                            bool overlapsLabel = sibling.Bounds.IntersectsWith(label.Bounds) &&
                                sibling.Left < label.Right && sibling.Right > label.Left;
                            if (belowLabel || overlapsLabel) sibling.Top += delta;
                        }
                    }
                }
                if (child.HasChildren) AdjustWrappedLabels(child);
            }
        }

        private void ApplyThemeRecursive(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                if (c is TabPage || c is Panel) {
                    if (c == headerPanel) {
                        c.BackColor = isDarkMode ? darkCard : Color.FromArgb(230, 230, 230);
                    } else {
                        c.BackColor = isDarkMode ? darkBg : lightBg;
                    }
                    c.ForeColor = isDarkMode ? darkText : lightText;
                } else if (c is ListView || c is ListBox) {
                    c.BackColor = isDarkMode ? darkCard : SystemColors.Window;
                    c.ForeColor = isDarkMode ? darkText : Color.Black;
                } else if (c is TextBox || c is ComboBox) {
                    c.BackColor = isDarkMode ? darkCard : SystemColors.Window;
                    c.ForeColor = isDarkMode ? darkText : Color.Black;
                } else if (c is Button) {
                    bool isAccent = (c == btnStart || c == btnStopSplit || c == btnMergeStart || c == btnStopMerge || c == btnConvStart || c == btnStopConv || c == btnCapStart || c == btnStopCap || c == btnMountImg || c == btnUnmountCommit || c == btnUnmountDiscard || c == btnStopMnt || c.BackColor == Color.LightSkyBlue || c.BackColor == Color.LightCoral);
                    if (isAccent) {
                        c.ForeColor = Color.Black;
                    } else {
                        c.BackColor = isDarkMode ? darkCard : SystemColors.Control;
                        c.ForeColor = isDarkMode ? darkText : Color.Black;
                    }
                } else if (c is Label || c is CheckBox) {
                    if (c != lblPreview && c != lblSplitProgress && c != lblMergeProgress && c != lblConvProgress && c != lblCapProgress && c != lblMntProgress) {
                        if (c.ForeColor == Color.Gray || c.ForeColor == Color.Silver) {
                            c.ForeColor = isDarkMode ? Color.Silver : Color.Gray;
                        } else {
                            c.ForeColor = isDarkMode ? darkText : lightText;
                        }
                    }
                }
                if (c.HasChildren) {
                    ApplyThemeRecursive(c);
                }
            }
        }

        // Cancel / Force Stop Process
        private void CancelCurrentProcess(TextBox logBox)
        {
            DialogResult res = MessageBox.Show("진행 중인 작업을 정말 강제 중지하시겠습니까?", "작업 중지 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (res != DialogResult.Yes) return;

            lock (processLock)
            {
                isCancelRequested = true;
                if (currentProcess != null && !currentProcess.HasExited)
                {
                    try
                    {
                        currentProcess.Kill();
                        if (logBox != null) {
                            logBox.AppendText("\r\n[작업 강제 중지] 사용자에 의해 작업이 중지되었습니다.\r\n");
                        }
                        LogToFile("사용자에 의해 DISM 작업 강제 중지됨.");
                    }
                    catch (Exception ex)
                    {
                        if (logBox != null) {
                            logBox.AppendText("\r\n[작업 중지 예외] " + ex.Message + "\r\n");
                        }
                    }
                }
            }
        }

        private void SafeUiInvoke(Action action)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            try {
                this.BeginInvoke((MethodInvoker)delegate {
                    if (!this.IsDisposed) action();
                });
            } catch { }
        }

        // Drag & Drop Handler
        private void HandleDroppedFile(string filePath, int preferredTab)
        {
            if (Directory.Exists(filePath)) {
                tabControl.SelectedIndex = 3;
                txtCapSrc.Text = filePath;
                if (string.IsNullOrEmpty(txtCapOut.Text)) {
                    string folderName = Path.GetFileName(filePath.TrimEnd('\\'));
                    if (string.IsNullOrEmpty(folderName)) folderName = "CapturedDrive";
                    txtCapOut.Text = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, folderName + ".wim");
                }
                return;
            }

            string ext = Path.GetExtension(filePath);
            if (!ext.Equals(".wim", StringComparison.OrdinalIgnoreCase) &&
                !ext.Equals(".esd", StringComparison.OrdinalIgnoreCase) &&
                !ext.Equals(".swm", StringComparison.OrdinalIgnoreCase) &&
                !ext.Equals(".iso", StringComparison.OrdinalIgnoreCase)) {
                MessageBox.Show(T("지원하지 않는 파일 형식입니다.\n(.wim, .esd, .swm, .iso 파일 또는 폴더만 드롭 가능)", "Unsupported file type.\n(Only .wim, .esd, .swm, .iso or folder supported)"),
                    T("안내", "Info"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (ext.Equals(".iso", StringComparison.OrdinalIgnoreCase)) {
                MountIsoAndLoadImage(filePath, preferredTab);
                return;
            }
            if (ext.Equals(".swm", StringComparison.OrdinalIgnoreCase)) {
                tabControl.SelectedIndex = 1;
                SetMergePathsFromSwm(filePath);
                return;
            }
            if (preferredTab == 4 && ext.Equals(".wim", StringComparison.OrdinalIgnoreCase)) {
                tabControl.SelectedIndex = 4;
                txtMntWim.Text = filePath;
                return;
            }
            if (preferredTab == 1) {
                SetMergePathsFromSwm(filePath);
            } else if (preferredTab == 2) {
                tabControl.SelectedIndex = 2;
                txtConvSrc.Text = filePath;
                AutoSetConvertOutPath(filePath);
            } else {
                tabControl.SelectedIndex = 0;
                txtFile.Text = filePath;
                string srcDir = Path.GetDirectoryName(filePath);
                string safeOut = GetWritableOutDir(srcDir);
                txtOut.Text = safeOut;
                if (IsReadOnlyDrive(srcDir)) {
                    txtLog.AppendText("안내: 읽기 전용(ISO/CD-ROM) 소스이므로 출력 폴더를 기본 쓰기 경로(" + safeOut + ")로 지정했습니다.\r\n");
                }
                UpdatePreview();
            }
        }

        private void MountIsoAndLoadImage(string isoPath, int preferredTab)
        {
            txtLog.AppendText("ISO 이미지 마운트 및 install.wim/esd 탐색 중: " + isoPath + "\r\n");
            ThreadPool.QueueUserWorkItem(state => {
                string driveLetter = null;
                string err = null;
                try {
                    string escaped = isoPath.Replace("'", "''");
                    string psCmd = string.Format(
                        "$img = Get-DiskImage -ImagePath '{0}' -ErrorAction SilentlyContinue; " +
                        "if (-not $img -or -not $img.Attached) {{ $img = Mount-DiskImage -ImagePath '{0}' -PassThru; Start-Sleep -Milliseconds 400 }}; " +
                        "($img | Get-Volume | Where-Object {{ $_.DriveLetter }} | Select-Object -First 1 -ExpandProperty DriveLetter)",
                        escaped);
                    string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(psCmd));
                    ProcessStartInfo psi = new ProcessStartInfo {
                        FileName = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell\\v1.0\\powershell.exe"),
                        Arguments = "-NoProfile -ExecutionPolicy Bypass -EncodedCommand " + encoded,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    };
                    using (Process p = Process.Start(psi)) {
                        string outStr = p.StandardOutput.ReadToEnd().Trim();
                        string errStr = p.StandardError.ReadToEnd().Trim();
                        p.WaitForExit();
                        if (!string.IsNullOrEmpty(outStr)) {
                            driveLetter = outStr.Substring(0, 1);
                        } else if (!string.IsNullOrEmpty(errStr)) {
                            err = errStr;
                        }
                    }
                } catch (Exception ex) {
                    err = ex.Message;
                }

                this.BeginInvoke((MethodInvoker)delegate {
                    if (err != null || string.IsNullOrEmpty(driveLetter)) {
                        MessageBox.Show("ISO 마운트에 실패했습니다: " + (err ?? "드라이브 문자를 찾을 수 없습니다."), "ISO 오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    mountedIsoPath = isoPath;
                    mountedIsoDriveLetter = driveLetter;
                    string wimCandidate = driveLetter + ":\\sources\\install.wim";
                    string esdCandidate = driveLetter + ":\\sources\\install.esd";
                    string found = File.Exists(wimCandidate) ? wimCandidate : (File.Exists(esdCandidate) ? esdCandidate : null);
                    if (found == null) {
                        MessageBox.Show(string.Format("마운트된 드라이브({0}:\\)에서 sources\\install.wim 또는 install.esd를 찾을 수 없습니다.", driveLetter), "안내", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    txtLog.AppendText(string.Format("ISO 마운트 완료 ({0}:\\) -> {1}\r\n", driveLetter, found));
                    if (found.EndsWith(".esd", StringComparison.OrdinalIgnoreCase) && preferredTab != 2) {
                        tabControl.SelectedIndex = 2;
                        txtConvSrc.Text = found;
                        cmbConvMode.SelectedIndex = 1;
                        AutoSetConvertOutPath(found);
                        txtConvLog.AppendText("ISO에서 install.esd를 불러왔습니다. (ESD ➔ WIM 변환 모드 자동 선택)\r\n");
                    } else {
                        HandleDroppedFile(found, preferredTab);
                    }
                });
            });
        }

        private void DismountIso(string isoPath)
        {
            try {
                string escaped = isoPath.Replace("'", "''");
                ProcessStartInfo psi = new ProcessStartInfo {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"Dismount-DiskImage -ImagePath '" + escaped + "' -ErrorAction SilentlyContinue\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                Process.Start(psi);
            } catch { }
        }

        private void LoadSettings()
        {
            try {
                string iniPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WimSplitter.ini");
                if (!File.Exists(iniPath)) return;
                bool captureThreadsValueSeen = false;
                bool? captureThreadsAuto = null;
                foreach (string raw in File.ReadAllLines(iniPath, Encoding.UTF8)) {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = raw.Substring(0, eq).Trim();
                    string v = raw.Substring(eq + 1).Trim();
                    if (k == "DarkMode" && v.Equals("true", StringComparison.OrdinalIgnoreCase)) {
                        if (!isDarkMode) ToggleTheme();
                    } else if (k == "Language" && (v == "ko" || v == "en")) {
                        currentLang = v;
                    } else if (k == "HighPriority") {
                        chkHighPriority.Checked = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                    } else if (k == "OpenFolder") {
                        chkOpenFolder.Checked = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                    } else if (k == "GenChecksum") {
                        chkGenChecksum.Checked = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                    } else if (k == "AutoVerify") {
                        chkAutoVerify.Checked = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                    } else if (k == "StageLocalSsd") {
                        chkStageLocalSsd.Checked = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                    } else if (k == "BeepOnDone") {
                        chkBeepOnDone.Checked = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                    } else if (k == "SplitSizeIndex") {
                        int idx;
                        if (int.TryParse(v, out idx) && idx >= 0 && idx < cmbSize.Items.Count) {
                            cmbSize.SelectedIndex = idx;
                        }
                    } else if (k == "LastOutDir" || k == "ScratchDir") {
                        // Legacy absolute paths are intentionally ignored for privacy.
                    } else if (k == "PreventSleep") {
                        preventSleep = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                    } else if (k == "DebugLog") {
                        debugLog = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                    } else if (k == "AutoCleanTemp") {
                        autoCleanTemp = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                    } else if (k == "AutoDismountIso") {
                        autoDismountIso = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                    } else if (k == "CaptureEngine") {
                        cmbCapEngine.SelectedIndex = v.Equals("wimlib", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                    } else if (k == "CaptureThreads") {
                        int threads;
                        if (int.TryParse(v, out threads) && threads >= numCapThreads.Minimum && threads <= numCapThreads.Maximum) {
                            numCapThreads.Value = threads;
                            captureThreadsValueSeen = true;
                        }
                    } else if (k == "CaptureThreadsAuto") {
                        captureThreadsAuto = v.Equals("true", StringComparison.OrdinalIgnoreCase);
                    }
                }
                if (captureThreadsAuto.HasValue) {
                    cmbCapThreadMode.SelectedIndex = captureThreadsAuto.Value ? 0 : 1;
                } else if (captureThreadsValueSeen) {
                    cmbCapThreadMode.SelectedIndex = 1;
                }
                UpdateCaptureThreadControls();
            } catch { }
        }

        private void SaveSettings()
        {
            try {
                string iniPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WimSplitter.ini");
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("DarkMode=" + (isDarkMode ? "true" : "false"));
                sb.AppendLine("Language=" + currentLang);
                sb.AppendLine("HighPriority=" + (chkHighPriority.Checked ? "true" : "false"));
                sb.AppendLine("OpenFolder=" + (chkOpenFolder.Checked ? "true" : "false"));
                sb.AppendLine("GenChecksum=" + (chkGenChecksum.Checked ? "true" : "false"));
                sb.AppendLine("AutoVerify=" + (chkAutoVerify.Checked ? "true" : "false"));
                sb.AppendLine("StageLocalSsd=" + (chkStageLocalSsd.Checked ? "true" : "false"));
                sb.AppendLine("BeepOnDone=" + (chkBeepOnDone.Checked ? "true" : "false"));
                sb.AppendLine("SplitSizeIndex=" + cmbSize.SelectedIndex);
                sb.AppendLine("PreventSleep=" + (preventSleep ? "true" : "false"));
                sb.AppendLine("DebugLog=" + (debugLog ? "true" : "false"));
                sb.AppendLine("AutoCleanTemp=" + (autoCleanTemp ? "true" : "false"));
                sb.AppendLine("AutoDismountIso=" + (autoDismountIso ? "true" : "false"));
                sb.AppendLine("CaptureEngine=" + (cmbCapEngine.SelectedIndex == 1 ? "wimlib" : "dism"));
                sb.AppendLine("CaptureThreads=" + numCapThreads.Value);
                sb.AppendLine("CaptureThreadsAuto=" + (cmbCapThreadMode.SelectedIndex == 0 ? "true" : "false"));
                File.WriteAllText(iniPath, sb.ToString(), Encoding.UTF8);
            } catch { }
        }

        private void ApplyLanguage(string lang)
        {
            currentLang = (lang == "en") ? "en" : "ko";
            bool en = (currentLang == "en");

            this.Text = "AhBi_WimToolkit v" + GetAppVersionString() + " (GUI)";
            lblHeader.Text = "AhBi_WimToolkit v" + GetAppVersionString();
            btnLangToggle.Text = en ? "KO" : "EN";
            btnOptions.Text = en ? "⚙ Opts" : "⚙ 설정";
            chkHighPriority.Text = en ? "High Priority" : "고속 처리 (우선순위)";
            btnThemeToggle.Text = isDarkMode ? (en ? "☀️ Light" : "☀️ 라이트 모드") : (en ? "🌙 Dark" : "🌙 다크 모드");

            tabSplit.Text = en ? "Split WIM/ESD" : "WIM/ESD 이미지 분할";
            tabMerge.Text = en ? "Merge SWM ➔ WIM" : "SWM ➔ WIM 이미지 병합";
            tabConvert.Text = en ? "Convert & Extract" : "포맷 변환 & 에디션 추출";
            tabCapture.Text = en ? "Capture Folder" : "폴더 ➔ WIM 캡처";
            tabMount.Text = en ? "Mount & Tools" : "마운트 & 배포 도구";
            tabPartitionInit.Text = en ? "Initialize Disk" : "파티션 초기화";

            lblFile.Text = en ? "WIM/ESD File:" : "WIM/ESD 파일:";
            btnFile.Text = en ? "Browse..." : "찾아보기...";
            btnInfo.Text = en ? "WIM Info" : "WIM 정보 보기";
            lblOut.Text = en ? "Output Folder:" : "출력 폴더:";
            btnOut.Text = en ? "Browse..." : "찾아보기...";
            btnUsb.Text = en ? "Detect USB" : "USB 자동 감지";
            lblSize.Text = en ? "Split Size(MB):" : "분할 크기(MB):";
            chkOpenFolder.Text = en ? "Open folder" : "완료 후 폴더 열기";
            chkGenChecksum.Text = en ? "SHA-256 Hash" : "SHA-256 해시 생성";
            chkAutoVerify.Text = en ? "Auto Verify" : "생성 후 자동 검증";
            chkStageLocalSsd.Text = en ? "USB staging" : "USB 로컬 스테이징";
            btnStart.Text = en ? "Start Split" : "분할 시작";
            btnStopSplit.Text = en ? "⛔ Stop" : "⛔ 작업 중지";
            btnVerifyHash.Text = en ? "Verify Hash" : "해시 검증";
            btnUsbHelper.Text = en ? "USB Helper" : "USB 보조";
            btnDevInfo.Text = en ? "About" : "제작자 정보";
            btnSplitClearLog.Text = en ? "Clear Log" : "로그 지우기";
            btnSplitSaveLog.Text = en ? "Save Log" : "로그 저장";

            lblSwm.Text = en ? "First SWM File:" : "첫번째 SWM 파일:";
            btnSwm.Text = en ? "Browse..." : "찾아보기...";
            lblOutWim.Text = en ? "Output WIM Path:" : "생성될 WIM 경로:";
            btnOutWim.Text = en ? "Browse..." : "찾아보기...";
            btnMergeStart.Text = en ? "Start Merge" : "병합 시작";
            btnStopMerge.Text = en ? "⛔ Stop" : "⛔ 작업 중지";
            btnSendTo.Text = en ? "SendTo" : "SendTo 등록";
            btnExportBat.Text = en ? "Export .bat" : "배치 내보내기";
            btnCompareWim.Text = en ? "Compare WIM" : "이미지 비교";
            btnMergeClearLog.Text = en ? "Clear Log" : "로그 지우기";
            btnMergeSaveLog.Text = en ? "Save Log" : "로그 저장";

            int convIdx = cmbConvMode.SelectedIndex;
            cmbConvMode.Items.Clear();
            cmbConvMode.Items.AddRange(en
                ? new object[] { "WIM ➔ ESD (High Compress)", "ESD ➔ WIM (Editable)", "Extract Specific Index" }
                : new object[] { "WIM ➔ ESD (고압축)", "ESD ➔ WIM (편집용)", "특정 Index 에디션 추출" });
            cmbConvMode.SelectedIndex = (convIdx >= 0 && convIdx < cmbConvMode.Items.Count) ? convIdx : 0;

            int capCompIdx = cmbCapCompress.SelectedIndex;
            cmbCapCompress.Items.Clear();
            cmbCapCompress.Items.AddRange(en
                ? new object[] { "max (High)", "fast (Normal)", "none (Uncompressed)" }
                : new object[] { "max (고압축)", "fast (표준)", "none (무압축)" });
            cmbCapCompress.SelectedIndex = (capCompIdx >= 0 && capCompIdx < cmbCapCompress.Items.Count) ? capCompIdx : 0;

            lblSrc.Text = en ? "Source Image:" : "원본 이미지 파일:";
            btnSrc.Text = en ? "Browse..." : "찾아보기...";
            lblMode.Text = en ? "Mode:" : "작업 모드:";
            lblIndex.Text = en ? "Image Index:" : "이미지 Index:";
            btnConvReloadIndexes.Text = en ? "Load" : "조회";
            if (!convImageSelectionReady && !convImageLoadTimer.Enabled && !File.Exists(txtConvSrc.Text.Trim())) {
                lblIndexHint.Text = en
                    ? "Select a source to load indexes, then choose one Index or all."
                    : "원본을 선택하면 Index 목록을 조회합니다. 단일 Index 또는 전체(all)를 선택하세요.";
            }
            lblConvOut.Text = en ? "Output Path:" : "출력 파일 경로:";
            btnConvOut.Text = en ? "Browse..." : "찾아보기...";
            chkBeepOnDone.Text = en ? "Beep on complete" : "작업 완료 시 알림음";
            chkShutdownOnDone.Text = en ? "Shutdown PC on done" : "작업 완료 후 PC 자동 종료";
            btnConvStart.Text = en ? "Start Convert" : "변환/추출 시작";
            btnStopConv.Text = en ? "⛔ Stop" : "⛔ 작업 중지";
            btnWimOptimize.Text = en ? "Optimize WIM" : "WIM 다이어트";
            btnDismCleanup.Text = en ? "DISM Cleanup" : "DISM 마운트 정리";
            btnBatchQueue.Text = en ? "Batch Queue" : "일괄 대기열";
            btnConvClearLog.Text = en ? "Clear Log" : "로그 지우기";
            btnConvSaveLog.Text = en ? "Save Log" : "로그 저장";

            lblCapSrc.Text = en ? "Source Folder:" : "캡처할 폴더:";
            btnCapSrc.Text = en ? "Browse..." : "찾아보기...";
            lblCapOsSources.Text = en ? "Windows sources:" : "Windows 원본:";
            btnCapScanOs.Text = en ? "Scan OS volumes" : "OS 찾기/갱신";
            cmbCapOsSources.AccessibleName = en ? "Discovered Windows installation source volumes" : "검색된 Windows 설치 원본 볼륨";
            btnCapScanOs.AccessibleName = en ? "Scan for Windows OS source volumes" : "Windows OS 원본 볼륨 검색";
            if (cmbCapOsSources.SelectedItem is CaptureOsSourceChoice) {
                ApplySelectedCaptureOsSource();
            } else if (!captureOsScanRunning) {
                lblCapOsSourceStatus.Text = en
                    ? "Scanning is read-only. The source path is set only after you explicitly select a listed volume."
                    : "검색은 읽기 전용입니다. 원본 경로는 목록에서 직접 선택한 후에만 설정됩니다.";
            }
            lblCapOut.Text = en ? "Output WIM Path:" : "생성될 WIM 경로:";
            btnCapOut.Text = en ? "Browse..." : "찾아보기...";
            lblCapEngine.Text = en ? "Capture engine:" : "캡처 엔진:";
            lblCapThreads.Text = en ? "Compression threads:" : "압축 스레드:";
            int capThreadModeIdx = cmbCapThreadMode.SelectedIndex;
            cmbCapThreadMode.Items.Clear();
            cmbCapThreadMode.Items.AddRange(en
                ? new object[] { string.Format("Auto ({0})", captureProcessorCount), "Manual" }
                : new object[] { string.Format("자동 ({0})", captureProcessorCount), "수동" });
            cmbCapThreadMode.SelectedIndex = capThreadModeIdx >= 0 && capThreadModeIdx < cmbCapThreadMode.Items.Count
                ? capThreadModeIdx : 0;
            lblCapPurpose.Text = en ? "Purpose:" : "용도:";
            int capPurposeIdx = cmbCapPurpose.SelectedIndex;
            cmbCapPurpose.Items.Clear();
            cmbCapPurpose.Items.AddRange(en
                ? new object[] { "Deployment", "Backup" }
                : new object[] { "배포용", "백업용" });
            cmbCapPurpose.SelectedIndex = (capPurposeIdx >= 0 && capPurposeIdx < cmbCapPurpose.Items.Count) ? capPurposeIdx : 1;
            int capEngineIdx = cmbCapEngine.SelectedIndex;
            cmbCapEngine.Items.Clear();
            cmbCapEngine.Items.AddRange(en
                ? new object[] { "DISM (Windows)", "wimlib (multi-threaded)" }
                : new object[] { "DISM (Windows)", "wimlib (멀티스레드)" });
            cmbCapEngine.SelectedIndex = (capEngineIdx >= 0 && capEngineIdx < cmbCapEngine.Items.Count) ? capEngineIdx : 0;
            UpdateCaptureThreadControls();
            lblCapName.Text = en ? "Image Name:" : "이미지 이름:";
            lblCapDescription.Text = en ? "Image description:" : "이미지 설명:";
            txtCapName.AccessibleName = en ? "Image name" : "이미지 이름";
            txtCapName.AccessibleDescription = en
                ? "Name recorded for the new WIM index. Blank uses CapturedImage."
                : "새 WIM Index에 기록할 이름입니다. 비워 두면 CapturedImage를 사용합니다.";
            txtCapDescription.AccessibleName = en ? "Image description" : "이미지 설명";
            txtCapDescription.AccessibleDescription = en
                ? "Optional description for the new WIM index. Leave blank to capture without a description."
                : "새 WIM Index의 선택적 설명입니다. 비워 두면 설명 없이 캡처합니다.";
            lblCapCompress.Text = en ? "Compress:" : "압축 방식:";
            chkCapAppend.Text = en ? "Append (/Append)" : "기존 WIM에 추가";
            chkCapIntegrity.Text = en ? "CheckIntegrity" : "무결성(/CheckIntegrity)";
            chkCapVerify.Text = en ? "Verify" : "캡처 후 검증";
            chkCapWimScript.Text = en ? "wimscript.ini" : "wimscript.ini 제외";
            btnCapEditWimScript.Text = en ? "Edit" : "제외 편집";
            btnCapPurposeGuide.Text = en ? "Purpose guide" : "용도 안내";
            btnCaptureProfiles.Text = en ? "Profiles" : "프로필";
            lblCapPreset.Text = en ? "Preset:" : "프리셋:";
            btnCapStart.Text = en ? "Start Capture" : "캡처 시작";
            btnStopCap.Text = en ? "⛔ Stop" : "⛔ 작업 중지";
            btnApplyImg.Text = en ? "Apply WIM (/Apply)" : "WIM 적용 (/Apply)";
            btnWinPeKit.Text = en ? "WinPE Batch Kit" : "WinPE 배치 키트";
            btnCapClearLog.Text = en ? "Clear Log" : "로그 지우기";
            btnCapSaveLog.Text = en ? "Save Log" : "로그 저장";

            lblMntWim.Text = en ? "Target WIM:" : "대상 WIM 파일:";
            btnMntWim.Text = en ? "Browse..." : "찾아보기...";
            lblMntIdx.Text = en ? "Index:" : "Index:";
            btnMntReloadIndexes.Text = en ? "Load" : "조회";
            if (!mntImageSelectionReady && !mntImageLoadTimer.Enabled && !File.Exists(txtMntWim.Text.Trim())) {
                lblMntIndexStatus.Text = en ? "Select a source to load image indexes." : "원본을 선택하면 Index 목록을 조회합니다.";
            }
            lblMntDir.Text = en ? "Mount Dir:" : "마운트 폴더:";
            chkMntReadOnly.Text = en ? "Read-Only" : "읽기 전용";
            btnMountImg.Text = en ? "Mount" : "마운트";
            btnOpenMntDir.Text = en ? "Open Dir" : "폴더 열기";
            btnAddDriver.Text = en ? "Add Driver" : "드라이버 주입";
            btnAddPkg.Text = en ? "Add Package" : "패키지 주입";
            btnUnmountCommit.Text = en ? "Commit" : "저장 언마운트";
            btnUnmountDiscard.Text = en ? "Discard" : "폐기 언마운트";
            btnStopMnt.Text = en ? "⛔ Stop" : "⛔ 작업 중지";
            btnMntStatus.Text = en ? "Mount status" : "마운트 조회";
            btnFat32Format.Text = en ? "USB FAT32 Format" : "USB FAT32 포맷";
            btnMakeIso.Text = en ? "Create Boot ISO" : "부팅 ISO 생성";
            btnVhdxTest.Text = en ? "Safe VHDX test" : "VHDX 안전 테스트";
            btnHistory.Text = en ? "Task History" : "작업 이력 보기";
            btnMntClearLog.Text = en ? "Clear Log" : "로그 지우기";
            btnMntSaveLog.Text = en ? "Save Log" : "로그 저장";

            lblPartitionInitIntro.Text = en
                ? "Warning: Existing partitions will be removed and data may become inaccessible. This is not a secure erase."
                : "주의: 기존 파티션이 제거되어 데이터에 접근할 수 없게 됩니다. 보안 삭제는 아닙니다.";
            lblPartitionInitDisk.Text = en ? "Disk:" : "디스크:";
            lblPartitionInitLayout.Text = en ? "Preset:" : "프리셋:";
            lblPartitionInitTargetNumber.Text = en ? "Target disk number:" : "대상 디스크 번호:";
            lblPartitionInitTargetNumber.AccessibleName = en
                ? "Select target disk number"
                : "대상 디스크 번호 선택";
            cmbPartitionInitTargetNumber.AccessibleName = en
                ? "Physical disk number to initialize"
                : "초기화할 물리 디스크 번호";
            btnPartitionInitRefresh.Text = en ? "Refresh" : "새로고침";
            linkPartitionInitDocs.Text = en
                ? "Microsoft layout guide: UEFI/GPT | BIOS/MBR"
                : "Microsoft 구성 안내: UEFI/GPT | BIOS/MBR";
            lblPartitionInitLog.Text = en ? "Operation result:" : "실행 결과:";
            lblPartitionInitStep1.Text = en ? "1. Select target disk" : "1. 대상 디스크 선택";
            lblPartitionInitStep1.AccessibleName = lblPartitionInitStep1.Text;
            lblPartitionInitStep2.Text = en
                ? "2. External disk opt-in"
                : "2. 외장 디스크 허용 (선택)";
            lblPartitionInitStep2.AccessibleName = lblPartitionInitStep2.Text;
            lblPartitionInitStep3.Text = en ? "3. Choose partition layout" : "3. 파티션 구성 선택";
            lblPartitionInitStep3.AccessibleName = lblPartitionInitStep3.Text;
            lblPartitionInitStep4.Text = en ? "4. Confirm and initialize" : "4. 확인 후 초기화";
            lblPartitionInitStep4.AccessibleName = lblPartitionInitStep4.Text;
            lblPartitionInitStep5.Text = en ? "5. Result and log" : "5. 결과 및 로그";
            lblPartitionInitStep5.AccessibleName = lblPartitionInitStep5.Text;
            chkPartitionInitAllowExternal.Text = en
                ? "Allow verified external/USB disk (off by default)"
                : "확인된 외장/USB 디스크 허용 (기본 해제)";
            chkPartitionInitAllowExternal.AccessibleName = en
                ? "Allow initializing an external/USB disk"
                : "외장/USB 디스크 초기화 허용";
            chkPartitionInitAllowExternal.AccessibleDescription = en
                ? "Available only for a disk positively classified as external. Off by default; it does not bypass safeguards for internal or unknown disks."
                : "외장으로 확인된 대상에서만 선택할 수 있습니다. 기본 해제이며 내장/구분 불명 디스크의 안전 검사를 우회하지 않습니다.";
            int initPreset = cmbPartitionInitLayout.SelectedIndex;
            cmbPartitionInitLayout.Items.Clear();
            cmbPartitionInitLayout.Items.AddRange(en
                ? new object[] {
                    "Standard · UEFI / GPT · minimum ESP",
                    "Recommended · UEFI / GPT · 500 MB ESP",
                    "Standard · BIOS / MBR · 100 MB system partition",
                    "Recommended · BIOS / MBR · 500 MB system partition"
                }
                : new object[] {
                    "표준 · UEFI / GPT · ESP 최소 크기",
                    "권장 · UEFI / GPT · ESP 500 MB",
                    "표준 · BIOS / MBR · 시스템 100 MB",
                    "권장 · BIOS / MBR · 시스템 500 MB"
                });
            cmbPartitionInitLayout.SelectedIndex = initPreset >= 0 && initPreset < cmbPartitionInitLayout.Items.Count ? initPreset : 0;
            foreach (object item in cmbPartitionInitDisk.Items) {
                PartitionInitializationChoice choice = item as PartitionInitializationChoice;
                if (choice != null) choice.IsEnglish = en;
            }
            if (!partitionInitInventoryLoading && cmbPartitionInitDisk.Items.Count == 0) {
                lblPartitionInitStatus.Text = en
                    ? "Refresh and select a disk. Blocking reasons appear in its details."
                    : "새로고침 후 디스크를 선택하세요. 차단 사유는 선택 상세에 표시됩니다.";
            }
            lblPartitionInitConfirmPrompt.Text = en
                ? "Review the exact disk, model, capacity, partition structure, and data-loss warning in the final confirmation."
                : "최종 확인 창에서 정확한 디스크·모델·용량·파티션 구조와 데이터 삭제 경고를 확인하세요.";
            btnPartitionInitExecute.Text = en ? "Initialize disk" : "초기화 및 생성";
            UpdatePartitionInitializationSizeRules();
            UpdatePartitionInitializationState();
            LayoutPartitionInitializationTab();
            foreach (TabPage page in tabControl.TabPages) ConfigureTabPageLayout(page);
            LayoutMainHeader();
            ApplyMainFooterLanguage();
        }

        // Helper & Preview
        private void UpdatePreview()
        {
            if (txtFile == null || cmbSize == null || lblPreview == null) return;
            string wimPath = txtFile.Text;
            if (!File.Exists(wimPath)) {
                lblPreview.Text = "예상 분할 파일: (파일 없음)";
                lblPreview.ForeColor = Color.Red;
                return;
            }

            int targetSize = GetSelectedSizeMB();
            if (targetSize <= 0) {
                lblPreview.Text = "예상 분할 파일: (크기 오류)";
                lblPreview.ForeColor = Color.Red;
                return;
            }

            try {
                FileInfo fi = new FileInfo(wimPath);
                double fileMB = (double)fi.Length / (1024 * 1024);
                int count = (int)Math.Ceiling(fileMB / targetSize);
                if (count < 1) count = 1;

                lblPreview.Text = string.Format("원본: {0:N0} MB ➔ 예상 {1}개{2}", fileMB, count,
                    (lastSummaryPath == wimPath && !string.IsNullOrEmpty(lastSummaryInfo)) ? " | " + lastSummaryInfo : "");
                lblPreview.ForeColor = isDarkMode ? Color.LightSkyBlue : Color.Blue;
                if (lastSummaryPath != wimPath) {
                    FetchWimSummaryAsync(wimPath, fileMB, count);
                }
            } catch {
                lblPreview.Text = "예상 분할 파일: 계산 실패";
            }
        }

        private void FetchWimSummaryAsync(string wimPath, double fileMB, int count)
        {
            string ext = Path.GetExtension(wimPath);
            if (!ext.Equals(".wim", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".esd", StringComparison.OrdinalIgnoreCase)) return;
            lastSummaryPath = wimPath;
            lastSummaryInfo = "";

            ThreadPool.QueueUserWorkItem(st => {
                string summary = "";
                try {
                    ProcessStartInfo psi = new ProcessStartInfo {
                        FileName = "dism.exe",
                        Arguments = string.Format("/Get-WimInfo /WimFile:\"{0}\"", wimPath),
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        StandardOutputEncoding = Encoding.Default,
                        CreateNoWindow = true
                    };
                    string output = "";
                    using (Process p = Process.Start(psi)) {
                        output = p.StandardOutput.ReadToEnd();
                        p.WaitForExit();
                    }
                    int idxCount = 0;
                    string firstName = "";
                    foreach (string raw in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) {
                        string line = raw.Trim();
                        if (Regex.IsMatch(line, @"^(?:Index|인덱스)\s*:\s*\d+", RegexOptions.IgnoreCase)) idxCount++;
                        if (string.IsNullOrEmpty(firstName)) {
                            Match mn = Regex.Match(line, @"^(?:Name|이름)\s*:\s*(.+)$", RegexOptions.IgnoreCase);
                            if (mn.Success) firstName = mn.Groups[1].Value.Trim();
                        }
                    }
                    if (idxCount > 0) {
                        if (firstName.Length > 20) firstName = firstName.Substring(0, 20) + "...";
                        summary = string.Format("에디션 {0}개 ({1})", idxCount, firstName);
                    }
                } catch { }

                if (!string.IsNullOrEmpty(summary)) {
                    this.BeginInvoke((MethodInvoker)delegate {
                        if (txtFile.Text == wimPath) {
                            lastSummaryInfo = summary;
                            lblPreview.Text = string.Format("원본: {0:N0} MB ➔ 예상 {1}개 | {2}", fileMB, count, summary);
                        }
                    });
                }
            });
        }

        private int GetSelectedSizeMB()
        {
            string val = cmbSize.Text;
            if (string.IsNullOrEmpty(val)) return 4000;
            string[] parts = val.Split(' ');
            int size;
            if (int.TryParse(parts[0], out size)) return size;
            return 4000;
        }

        private void LogToFile(string message)
        {
            try {
                string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WimSplitter.log");
                if (File.Exists(logPath) && new FileInfo(logPath).Length > 5L * 1024L * 1024L) {
                    string bakPath = logPath + ".bak";
                    if (File.Exists(bakPath)) File.Delete(bakPath);
                    File.Move(logPath, bakPath);
                }
                string safeMessage = SanitizePersistentText(message);
                string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1}\r\n", DateTime.Now, safeMessage);
                File.AppendAllText(logPath, line, Encoding.UTF8);
            } catch { }
            if (isWinPe) AppendWinPeRecoveryLog(message);
        }

        private static long GetConservativeCaptureBudget(long sourceVolumeUsedBytes, long existingOutputBytes, bool appendToExisting)
        {
            long budget = Math.Max(0, sourceVolumeUsedBytes);
            if (!appendToExisting) return budget;
            try { return checked(budget + Math.Max(0, existingOutputBytes)); }
            catch (OverflowException) { return long.MaxValue; }
        }

        private string GetWinPeRecoveryLogPath()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WimSplitter-WinPE.log");
        }

        private void SetWinPeRecoveryLogDestination(string operation, string sourcePath, string targetPath, string engine)
        {
            if (!isWinPe) return;
            string destination = "";
            string candidate = operation == "capture" ? targetPath :
                (operation == "partition-initialize" ? AppDomain.CurrentDomain.BaseDirectory : sourcePath);
            try {
                string directory = Directory.Exists(candidate) ? candidate : Path.GetDirectoryName(Path.GetFullPath(candidate));
                string writeError;
                if (!string.IsNullOrWhiteSpace(directory) && IsDirectoryWritable(directory, out writeError))
                    destination = Path.Combine(directory, "WimSplitter-WinPE.log");
            } catch { }
            activeWinPeRecoveryLogPath = string.Equals(destination, GetWinPeRecoveryLogPath(), StringComparison.OrdinalIgnoreCase)
                ? "" : destination;
            AppendWinPeRecoveryLog(string.Format(CultureInfo.InvariantCulture,
                "=== {0} started ===\r\nWinPE={1}; NativeArchitecture={2}; ProcessArchitecture={3}; CLR={4}; Administrator={5}\r\nSource={6}\r\nTarget={7}\r\nEngine={8}\r\n",
                operation, isWinPe, nativeArchitecture, IntPtr.Size == 8 ? "x64" : "x86", Environment.Version,
                IsCurrentUserAdministrator(), sourcePath ?? "", targetPath ?? "", engine ?? ""));
            if (!string.IsNullOrWhiteSpace(lastWinPeRecoveryLogError)) {
                MessageBox.Show(this,
                        T("복구 로그 사본을 하나 이상 기록하지 못했습니다. 성공한 저장 위치가 있더라도 아래 실패 경로를 확인하세요. 작업은 계속할 수 있지만 모든 사본을 기록하지 못할 수 있습니다.\n",
                            "One or more recovery-log copies could not be written. Review the failed paths below even if another copy succeeded. The operation may continue, but not every copy may be available.\n") +
                        lastWinPeRecoveryLogError,
                    T("WinPE 복구 로그 저장 경고", "WinPE recovery log warning"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void AppendWinPeRecoveryLog(string message)
        {
            if (!isWinPe) return;
            string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss.fff}] {1}\r\n", DateTime.Now, message ?? "");
            string primaryPath = GetWinPeRecoveryLogPath();
            string[] paths = string.IsNullOrWhiteSpace(activeWinPeRecoveryLogPath) ||
                string.Equals(primaryPath, activeWinPeRecoveryLogPath, StringComparison.OrdinalIgnoreCase)
                ? new[] { primaryPath }
                : new[] { primaryPath, activeWinPeRecoveryLogPath };
            lock (winPeRecoveryLogLock) {
                List<string> failures = new List<string>();
                List<string> writtenPaths = new List<string>();
                foreach (string path in paths.Distinct(StringComparer.OrdinalIgnoreCase)) {
                    try {
                        string directory = Path.GetDirectoryName(path);
                        if (!Directory.Exists(directory)) {
                            failures.Add(path + ": directory unavailable");
                            continue;
                        }
                        if (File.Exists(path) && new FileInfo(path).Length > 8L * 1024L * 1024L) {
                            string backup = path + "." + DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + ".bak";
                            File.Move(path, backup);
                        }
                        File.AppendAllText(path, line, Encoding.UTF8);
                        writtenPaths.Add(path);
                    } catch (Exception ex) {
                        failures.Add(path + ": " + ex.Message);
                    }
                }
                lastWinPeRecoveryLogError = failures.Count == 0 ? "" :
                    "Persisted: " + (writtenPaths.Count == 0 ? "none" : string.Join("; ", writtenPaths.ToArray())) +
                    Environment.NewLine + "Failed: " + string.Join(Environment.NewLine, failures.ToArray());
            }
        }

        private static string SanitizePersistentText(string text)
        {
            if (string.IsNullOrEmpty(text)) return text ?? "";
            string value = Regex.Replace(text, @"(?i)(?:[A-Z]:\\|\\\\)[^\r\n\t""<>|]+", "<local-path>");
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(userProfile)) {
                value = Regex.Replace(value, Regex.Escape(userProfile), "%USERPROFILE%", RegexOptions.IgnoreCase);
            }
            string userName = Environment.UserName;
            if (!string.IsNullOrEmpty(userName)) {
                value = Regex.Replace(value, @"(?<![\w.-])" + Regex.Escape(userName) + @"(?![\w.-])", "<user>", RegexOptions.IgnoreCase);
            }
            return value;
        }

        private static string GetLocalDataPath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WimSplitter", "local-data.xml");
        }

        private void LoadLocalData()
        {
            try {
                string path = GetLocalDataPath();
                if (File.Exists(path)) {
                    XmlSerializer serializer = new XmlSerializer(typeof(LocalData));
                    using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)) {
                        localData = serializer.Deserialize(stream) as LocalData;
                    }
                }
                if (localData == null) localData = new LocalData();
                if (localData.Operations == null) localData.Operations = new List<OperationRecord>();
                if (localData.CaptureProfiles == null) localData.CaptureProfiles = new List<CaptureProfile>();
                if (localData.AnswerProfiles == null) localData.AnswerProfiles = new List<AnswerProfile>();
                bool changed = false;
                foreach (OperationRecord record in localData.Operations) {
                    if (record != null && string.Equals(record.State, "running", StringComparison.OrdinalIgnoreCase)) {
                        record.State = "interrupted";
                        record.CompletedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                        record.ResultSummary = "Interrupted by application shutdown; not resumed automatically.";
                        changed = true;
                    }
                }
                EnsureBuiltInCaptureProfiles();
                if (changed) SaveLocalData();
            } catch (Exception ex) {
                localData = new LocalData();
                EnsureBuiltInCaptureProfiles();
                MessageBox.Show(T("개인 로컬 작업 데이터/프로필을 불러오지 못했습니다. 새 로컬 데이터로 시작합니다.\n",
                    "Could not load local task/profile data. Starting with fresh local data.\n") + SanitizePersistentText(ex.Message),
                    T("로컬 데이터 읽기 오류", "Local data read error"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void SaveLocalData()
        {
            lock (localDataLock) {
                string path = GetLocalDataPath();
                string directory = Path.GetDirectoryName(path);
                Directory.CreateDirectory(directory);
                string tempPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try {
                    XmlSerializer serializer = new XmlSerializer(typeof(LocalData));
                    using (FileStream stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                        serializer.Serialize(stream, localData);
                        stream.Flush(true);
                    }
                    if (File.Exists(path)) File.Replace(tempPath, path, null);
                    else File.Move(tempPath, path);
                } finally {
                    if (File.Exists(tempPath)) File.Delete(tempPath);
                }
            }
        }

        private static string ProtectLocalPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            byte[] plain = Encoding.UTF8.GetBytes(Path.GetFullPath(path));
            byte[] protectedBytes = ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(protectedBytes);
        }

        private static string UnprotectLocalPath(string protectedValue)
        {
            if (string.IsNullOrWhiteSpace(protectedValue)) return "";
            byte[] encrypted = Convert.FromBase64String(protectedValue);
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser));
        }

        private static string CreatePathSummary(string path, string kind)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            string canonical = Path.GetFullPath(path).TrimEnd('\\', '/').ToUpperInvariant();
            using (SHA256 sha = SHA256.Create()) {
                byte[] digest = sha.ComputeHash(Encoding.UTF8.GetBytes(canonical));
                string hex = BitConverter.ToString(digest).Replace("-", "").Substring(0, 12).ToLowerInvariant();
                return kind + "-" + hex;
            }
        }

        private static string CreateTemporaryImageOutputPath(string outputPath)
        {
            string fullOutputPath = Path.GetFullPath(outputPath);
            string directory = Path.GetDirectoryName(fullOutputPath);
            string name = Path.GetFileNameWithoutExtension(fullOutputPath);
            string extension = Path.GetExtension(fullOutputPath);
            string temporaryPath;
            do {
                temporaryPath = Path.Combine(directory,
                    name + ".wimsplitter-" + Guid.NewGuid().ToString("N") + extension);
            } while (File.Exists(temporaryPath) || Directory.Exists(temporaryPath));
            return temporaryPath;
        }

        private static void CommitTemporaryImageOutput(string tempPath, string outputPath, bool outputExisted,
            long originalLength, DateTime originalLastWriteUtc)
        {
            string tempDirectory = Path.GetDirectoryName(Path.GetFullPath(tempPath));
            string outputDirectory = Path.GetDirectoryName(Path.GetFullPath(outputPath));
            if (!string.Equals(tempDirectory, outputDirectory, StringComparison.OrdinalIgnoreCase)) {
                throw new IOException("The temporary image and destination must be in the same directory.");
            }
            if (!File.Exists(tempPath)) throw new FileNotFoundException("The temporary image output was not created.", tempPath);

            if (outputExisted) {
                if (!File.Exists(outputPath)) {
                    throw new IOException("The existing destination disappeared before the new image could be committed.");
                }
                FileInfo current = new FileInfo(outputPath);
                if (current.Length != originalLength || current.LastWriteTimeUtc != originalLastWriteUtc) {
                    throw new IOException("The existing destination changed during the operation; it was not overwritten.");
                }
                File.Replace(tempPath, outputPath, null);
            } else {
                if (File.Exists(outputPath) || Directory.Exists(outputPath)) {
                    throw new IOException("A destination appeared during the operation; it was not overwritten.");
                }
                File.Move(tempPath, outputPath);
            }
        }

        private static void DeleteTemporaryImageOutput(string tempPath)
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }

        private static List<string> GetSplitOutputFiles(string outputDirectory, string baseName)
        {
            List<string> matches = new List<string>();
            foreach (string path in Directory.GetFiles(outputDirectory, "*.swm")) {
                string candidate = Path.GetFileNameWithoutExtension(path);
                if (candidate.Equals(baseName, StringComparison.OrdinalIgnoreCase)) {
                    matches.Add(path);
                    continue;
                }
                if (!candidate.StartsWith(baseName, StringComparison.OrdinalIgnoreCase)) continue;
                string suffix = candidate.Substring(baseName.Length);
                if (suffix.Length > 0 && suffix.All(char.IsDigit)) matches.Add(path);
            }
            return matches;
        }

        private static string CreateNonConflictingSplitBaseName(string outputDirectory, string baseName)
        {
            string candidate;
            do {
                candidate = baseName + "_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            } while (GetSplitOutputFiles(outputDirectory, candidate).Count > 0 ||
                File.Exists(Path.Combine(outputDirectory, candidate + ".checksum.sha256")) ||
                Directory.Exists(Path.Combine(outputDirectory, candidate + ".checksum.sha256")));
            return candidate;
        }

        private static string CreateNonConflictingBatchOutputPath(string directory, string baseName, string extension)
        {
            string candidate;
            do {
                candidate = Path.Combine(directory, baseName + "_" + Guid.NewGuid().ToString("N").Substring(0, 8) + extension);
            } while (File.Exists(candidate) || Directory.Exists(candidate));
            return candidate;
        }

        private static List<string> GetExistingIsoCopyConflicts(string isoRoot, string usbRoot, bool excludeInstallImages)
        {
            string sourceRoot = Path.GetFullPath(isoRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            string destinationRoot = Path.GetFullPath(usbRoot);
            List<string> conflicts = new List<string>();
            foreach (string sourceFile in Directory.GetFiles(sourceRoot, "*", SearchOption.AllDirectories)) {
                string relativePath = sourceFile.Substring(sourceRoot.Length);
                if (excludeInstallImages &&
                    (relativePath.Equals("sources\\install.wim", StringComparison.OrdinalIgnoreCase) ||
                     relativePath.Equals("sources\\install.esd", StringComparison.OrdinalIgnoreCase))) continue;
                string destinationFile = Path.Combine(destinationRoot, relativePath);
                if (File.Exists(destinationFile)) conflicts.Add(relativePath);
            }
            return conflicts;
        }

        private static bool TryGetUsbTargetInfo(string path, out UsbTargetInfo info, out string error)
        {
            info = null;
            error = null;
            try {
                string root = Path.GetPathRoot(Path.GetFullPath(path));
                if (string.IsNullOrEmpty(root)) {
                    error = "The target path does not resolve to a drive volume.";
                    return false;
                }
                DriveInfo drive = new DriveInfo(root);
                if (!drive.IsReady) {
                    error = "The target volume is not ready.";
                    return false;
                }
                string windowsRoot = Path.GetPathRoot(Environment.SystemDirectory);
                string fileSystem = drive.DriveFormat;
                error = GetUsbTargetValidationError(drive.DriveType, drive.IsReady, fileSystem, root, windowsRoot);
                if (!string.IsNullOrEmpty(error)) return false;
                info = new UsbTargetInfo {
                    Root = root,
                    VolumeLabel = drive.VolumeLabel,
                    FileSystem = fileSystem,
                    DriveType = drive.DriveType,
                    TotalBytes = drive.TotalSize,
                    FreeBytes = drive.AvailableFreeSpace
                };
                return true;
            } catch (Exception ex) {
                error = ex.Message;
                return false;
            }
        }

        private static string GetUsbTargetValidationError(DriveType driveType, bool isReady, string fileSystem,
            string root, string windowsRoot)
        {
            if (!isReady) return "The target volume is not ready.";
            if (driveType != DriveType.Removable) {
                return driveType == DriveType.Fixed
                    ? "The target is a fixed/internal disk (or is reported as fixed). Only a removable drive is accepted."
                    : "The target is not a removable USB volume.";
            }
            if (!string.IsNullOrEmpty(windowsRoot) &&
                string.Equals(Path.GetFullPath(root), Path.GetFullPath(windowsRoot), StringComparison.OrdinalIgnoreCase))
                return "The target is the volume containing the running Windows installation.";
            if (string.IsNullOrEmpty(fileSystem) ||
                (!fileSystem.Equals("FAT32", StringComparison.OrdinalIgnoreCase) &&
                 !fileSystem.Equals("NTFS", StringComparison.OrdinalIgnoreCase)))
                return "Unsupported USB filesystem '" + (fileSystem ?? "") + "'. Use FAT32 or NTFS; exFAT and other filesystems are not accepted.";
            return null;
        }

        private static bool TryBuildIsoCopyPlan(string isoRoot, bool excludeInstallImages, out List<string> files,
            out long requiredBytes, out string error)
        {
            files = new List<string>();
            requiredBytes = 0;
            error = null;
            try {
                string sourceRoot = Path.GetFullPath(isoRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                    Path.DirectorySeparatorChar;
                if (!Directory.Exists(sourceRoot)) throw new DirectoryNotFoundException("The mounted ISO folder is unavailable.");
                string[] allFiles = Directory.GetFiles(sourceRoot, "*", SearchOption.AllDirectories);
                HashSet<string> relativePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string sourceFile in allFiles) {
                    string relativePath = sourceFile.Substring(sourceRoot.Length);
                    relativePaths.Add(relativePath);
                    bool installImage = relativePath.Equals("sources\\install.wim", StringComparison.OrdinalIgnoreCase) ||
                        relativePath.Equals("sources\\install.esd", StringComparison.OrdinalIgnoreCase);
                    if (excludeInstallImages && installImage) continue;
                    long length = new FileInfo(sourceFile).Length;
                    if (length > long.MaxValue - requiredBytes) throw new IOException("The required copy size is too large to calculate.");
                    requiredBytes += length;
                    files.Add(sourceFile);
                }
                if (!relativePaths.Contains("setup.exe") || !relativePaths.Contains("sources\\boot.wim"))
                    throw new InvalidDataException("The ISO is missing required installation files: setup.exe and/or sources\\boot.wim.");
                if (!relativePaths.Contains("sources\\install.wim") && !relativePaths.Contains("sources\\install.esd"))
                    throw new InvalidDataException("The ISO has no sources\\install.wim or sources\\install.esd image.");
                if (!relativePaths.Contains("bootmgr") ||
                    !relativePaths.Any(path => path.StartsWith("efi\\boot\\", StringComparison.OrdinalIgnoreCase) &&
                        path.EndsWith(".efi", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("The ISO is missing a required BIOS or UEFI boot loader (bootmgr and efi\\boot\\*.efi).");
                return true;
            } catch (Exception ex) {
                error = ex.Message;
                files.Clear();
                requiredBytes = 0;
                return false;
            }
        }

        private static IsoCopyResult CopyUsbIsoFilesAndVerify(string isoRoot, string usbRoot, bool excludeInstallImages)
        {
            List<string> files;
            long requiredBytes;
            string planError;
            if (!TryBuildIsoCopyPlan(isoRoot, excludeInstallImages, out files, out requiredBytes, out planError))
                return new IsoCopyResult { Error = planError };

            UsbTargetInfo target;
            string targetError;
            if (!TryGetUsbTargetInfo(usbRoot, out target, out targetError))
                return new IsoCopyResult { Error = targetError };
            if (requiredBytes > target.FreeBytes)
                return new IsoCopyResult { Error = "USB free space changed or is insufficient; copy was stopped before writing." };
            string oversizedFile = GetOversizedFat32SourceFile(files, isoRoot, target.FileSystem);
            if (!string.IsNullOrEmpty(oversizedFile))
                return new IsoCopyResult { Error = "A file to copy exceeds the FAT32 4 GiB limit: " + oversizedFile };
            return CopyIsoFilesWithVerification(isoRoot, usbRoot, excludeInstallImages);
        }

        private static string GetOversizedFat32SourceFile(List<string> files, string sourceRoot, string fileSystem)
        {
            if (!fileSystem.Equals("FAT32", StringComparison.OrdinalIgnoreCase)) return null;
            string normalizedRoot = Path.GetFullPath(sourceRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            foreach (string file in files) {
                if (new FileInfo(file).Length > 0xFFFFFFFFL) return file.Substring(normalizedRoot.Length);
            }
            return null;
        }

        private static int CountFilesRecursively(string root)
        {
            return Directory.GetFiles(root, "*", SearchOption.AllDirectories).Length;
        }

        private static string ComputeUsbCopySha256(string path)
        {
            using (SHA256 sha256 = SHA256.Create())
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)) {
                return BitConverter.ToString(sha256.ComputeHash(stream)).Replace("-", "");
            }
        }

        private static IsoCopyResult CopyIsoFilesWithVerification(string isoRoot, string usbRoot, bool excludeInstallImages)
        {
            IsoCopyResult result = new IsoCopyResult();
            try {
                List<string> files;
                long requiredBytes;
                string planError;
                if (!TryBuildIsoCopyPlan(isoRoot, excludeInstallImages, out files, out requiredBytes, out planError))
                    throw new InvalidDataException(planError);
                result.FilesBefore = CountFilesRecursively(usbRoot);
                string sourceRoot = Path.GetFullPath(isoRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                    Path.DirectorySeparatorChar;
                foreach (string sourceFile in files) {
                    string relativePath = sourceFile.Substring(sourceRoot.Length);
                    string destinationFile = Path.Combine(usbRoot, relativePath);
                    string destinationDirectory = Path.GetDirectoryName(destinationFile);
                    if (!Directory.Exists(destinationDirectory)) Directory.CreateDirectory(destinationDirectory);
                    File.Copy(sourceFile, destinationFile, true);
                    result.FilesCopied++;
                    if (!string.Equals(ComputeUsbCopySha256(sourceFile), ComputeUsbCopySha256(destinationFile), StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("SHA-256 verification failed for " + relativePath);
                    result.FilesHashVerified++;
                }
                if (!File.Exists(Path.Combine(usbRoot, "setup.exe")) ||
                    !File.Exists(Path.Combine(usbRoot, "sources\\boot.wim")) ||
                    !File.Exists(Path.Combine(usbRoot, "bootmgr")) ||
                    !Directory.Exists(Path.Combine(usbRoot, "efi\\boot")) ||
                    Directory.GetFiles(Path.Combine(usbRoot, "efi\\boot"), "*.efi", SearchOption.TopDirectoryOnly).Length == 0)
                    throw new InvalidDataException("Post-copy check failed: setup.exe, sources\\boot.wim, bootmgr, or an EFI boot loader is missing.");
            } catch (Exception ex) {
                result.Error = ex.Message;
            } finally {
                try {
                    if (Directory.Exists(usbRoot)) result.FilesAfter = CountFilesRecursively(usbRoot);
                } catch (Exception ex) {
                    if (string.IsNullOrEmpty(result.Error)) result.Error = "Could not count target files after copying: " + ex.Message;
                }
            }
            return result;
        }

        private bool ConfirmUsbTargetPreflight(string path, long requiredBytes, string operation, out UsbTargetInfo info,
            List<string> files = null, string sourceRoot = null)
        {
            string error;
            if (!TryGetUsbTargetInfo(path, out info, out error)) {
                MessageBox.Show(T("USB 대상 사전 점검을 통과하지 못했습니다:\n", "USB target preflight failed:\n") + error,
                    T("대상 확인 실패", "Target check failed"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            if (requiredBytes > info.FreeBytes) {
                MessageBox.Show(string.Format(T("USB 여유 공간이 부족합니다.\n필요: {0:N2} GB\n사용 가능: {1:N2} GB",
                    "The USB does not have enough free space.\nRequired: {0:N2} GB\nAvailable: {1:N2} GB"),
                    (double)requiredBytes / (1024L * 1024L * 1024L), (double)info.FreeBytes / (1024L * 1024L * 1024L)),
                    T("공간 부족", "Insufficient space"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            if (files != null) {
                string oversizedFile = GetOversizedFat32SourceFile(files, sourceRoot, info.FileSystem);
                if (!string.IsNullOrEmpty(oversizedFile)) {
                    MessageBox.Show(T("FAT32는 단일 파일이 4 GiB를 초과하면 저장할 수 없습니다:\n", "FAT32 cannot store a single file larger than 4 GiB:\n") +
                        oversizedFile, T("파일시스템 제한", "Filesystem limit"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            }
            if (info.FileSystem.Equals("NTFS", StringComparison.OrdinalIgnoreCase) &&
                MessageBox.Show(T("대상은 NTFS USB입니다. 일부 UEFI 펌웨어는 NTFS에서 직접 부팅하지 못할 수 있습니다.\n작업: ",
                    "The target is an NTFS USB. Some UEFI firmware cannot boot directly from NTFS.\nOperation: ") + operation +
                    T("\n\n계속하시겠습니까?", "\n\nContinue?"),
                    T("펌웨어 호환성 확인", "Confirm firmware compatibility"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return false;
            return true;
        }

        private string FormatUsbTargetSummary(UsbTargetInfo info)
        {
            return string.Format(T("대상 볼륨: {0}  이름: {1}  종류: 이동식  파일시스템: {2}\n용량: {3:N1} GB  여유 공간: {4:N1} GB\n같은 경로 파일만 확인 후 덮어쓰며, 다른 파일은 삭제하지 않습니다.",
                "Target volume: {0}  Label: {1}  Type: removable  Filesystem: {2}\nCapacity: {3:N1} GB  Free: {4:N1} GB\nOnly confirmed same-path files may be overwritten; other files are not deleted."),
                info.Root, string.IsNullOrEmpty(info.VolumeLabel) ? T("(이름 없음)", "(no label)") : info.VolumeLabel,
                info.FileSystem, (double)info.TotalBytes / (1024L * 1024L * 1024L),
                (double)info.FreeBytes / (1024L * 1024L * 1024L));
        }

        private bool ConfirmExistingIsoCopyTargets(string isoRoot, string usbRoot, bool excludeInstallImages)
        {
            List<string> conflicts;
            try {
                conflicts = GetExistingIsoCopyConflicts(isoRoot, usbRoot, excludeInstallImages);
            } catch (Exception ex) {
                MessageBox.Show(T("ISO와 대상 파일 충돌을 확인하지 못했습니다: ", "Could not check ISO copy conflicts: ") + ex.Message,
                    T("복사 사전 점검 실패", "Copy preflight failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            if (conflicts.Count == 0) return true;

            string sample = string.Join("\n", conflicts.Take(8).ToArray());
            if (conflicts.Count > 8) sample += "\n...";
            string message = string.Format(T(
                "대상 USB에 같은 경로의 기존 파일 {0}개가 있습니다. 아래 파일은 복사 중 덮어씁니다. 다른 파일은 삭제하지 않습니다.\n\n{1}\n\n계속하시겠습니까?",
                "{0} existing file(s) on the target USB have matching paths and will be overwritten. Other files will not be deleted.\n\n{1}\n\nContinue?"),
                conflicts.Count, sample);
            return MessageBox.Show(message, T("기존 USB 파일 덮어쓰기 확인", "Confirm overwriting existing USB files"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        private OperationRecord BeginTrackedOperation(string operation, string source, string target,
            string index, string engine)
        {
            OperationRecord record = null;
            bool isResumedRecord = false;
            if (!string.IsNullOrEmpty(resumedOperationRecordId)) {
                OperationRecord resumedRecord = localData.Operations.FirstOrDefault(item =>
                    string.Equals(item.Id, resumedOperationRecordId, StringComparison.Ordinal));
                if (resumedRecord != null && string.Equals(resumedRecord.Operation, operation, StringComparison.OrdinalIgnoreCase)) {
                    record = resumedRecord;
                    isResumedRecord = true;
                }
                resumedOperationRecordId = null;
            }
            try {
                if (record == null) {
                    record = new OperationRecord {
                        Id = Guid.NewGuid().ToString("N"),
                        Operation = operation,
                        SourceProtected = ProtectLocalPath(source),
                        TargetProtected = ProtectLocalPath(target),
                        SourceSummary = CreatePathSummary(source, "source"),
                        TargetSummary = CreatePathSummary(target, "target"),
                        Index = index ?? "",
                        Engine = engine ?? ""
                    };
                    lock (localDataLock) localData.Operations.Add(record);
                }
                record.Operation = operation;
                record.State = "running";
                record.StartedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                record.CompletedUtc = "";
                record.ElapsedMilliseconds = 0;
                record.ResultSummary = "";
                activeOperationRecordId = record.Id;
                SaveLocalData();
                return record;
            } catch (Exception ex) {
                if (record != null) {
                    lock (localDataLock) {
                        if (isResumedRecord) {
                            record.State = "queued";
                            record.StartedUtc = "";
                            record.CompletedUtc = "";
                            record.ElapsedMilliseconds = 0;
                            record.ResultSummary = "Inputs restored; awaiting explicit user start and fresh preflight.";
                        } else localData.Operations.Remove(record);
                    }
                }
                activeOperationRecordId = null;
                MessageBox.Show(T("작업 기록을 안전하게 저장하지 못해 실행을 시작하지 않았습니다: ",
                    "Could not safely persist the operation record; the task was not started: ") + SanitizePersistentText(ex.Message),
                    T("작업 기록 저장 실패", "Could not save operation record"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return null;
            }
        }

        private OperationRecord EnqueueOperation(string operation, string source, string target,
            string index, string engine, string options)
        {
            OperationRecord record = new OperationRecord {
                Id = Guid.NewGuid().ToString("N"),
                Operation = operation,
                State = "queued",
                SourceProtected = ProtectLocalPath(source),
                TargetProtected = ProtectLocalPath(target),
                SourceSummary = CreatePathSummary(source, "source"),
                TargetSummary = CreatePathSummary(target, "target"),
                Index = index ?? "",
                Engine = engine ?? "",
                OptionsProtected = ProtectLocalPathContent(options ?? "")
            };
            lock (localDataLock) localData.Operations.Add(record);
            try { SaveLocalData(); }
            catch {
                lock (localDataLock) localData.Operations.Remove(record);
                throw;
            }
            return record;
        }

        private string BuildCaptureQueueOptions(string[] captureMetadata)
        {
            string customPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wimscript_custom.ini");
            string exclusions = File.Exists(customPath)
                ? File.ReadAllText(customPath, Encoding.UTF8)
                : GetDefaultWimScriptContent();
            return string.Join("\n", new[] {
                "compress=" + cmbCapCompress.SelectedIndex,
                "threads=" + (int)numCapThreads.Value,
                "threadsAuto=" + (cmbCapThreadMode.SelectedIndex == 0 ? "1" : "0"),
                "verify=" + (chkCapVerify.Checked ? "1" : "0"),
                "integrity=" + (chkCapIntegrity.Checked ? "1" : "0"),
                "exclusions=" + (chkCapWimScript.Checked ? "1" : "0"),
                "bootable=" + (chkCapBootable.Checked ? "1" : "0"),
                "purpose=" + cmbCapPurpose.SelectedIndex,
                "append=" + (chkCapAppend.Checked ? "1" : "0"),
                "imageName=" + captureMetadata[0],
                "imageDescription=" + captureMetadata[1],
                "exclusionContent=" + Convert.ToBase64String(Encoding.UTF8.GetBytes(exclusions))
            });
        }

        private Dictionary<string, string> ParseOperationOptions(string serialized)
        {
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in (serialized ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) {
                int separator = line.IndexOf('=');
                if (separator > 0) values[line.Substring(0, separator)] = line.Substring(separator + 1);
            }
            return values;
        }

        private string BuildApplyQueueOptions(CheckBox integrity, CheckBox verify, CheckBox compact,
            CheckBox formatTarget, ComboBox formatFileSystem, CheckBox applyUnattend, CheckBox runBcdboot,
            CheckBox autoBoot, ComboBox bootMode, string bootTarget)
        {
            return string.Join("\n", new[] {
                "integrity=" + (integrity.Checked ? "1" : "0"),
                "verify=" + (verify.Checked ? "1" : "0"),
                "compact=" + (compact.Checked ? "1" : "0"),
                "formatTarget=" + (formatTarget.Checked ? "1" : "0"),
                "formatFileSystem=" + formatFileSystem.SelectedIndex.ToString(CultureInfo.InvariantCulture),
                "applyUnattend=" + (applyUnattend.Checked ? "1" : "0"),
                "runBcdboot=" + (runBcdboot.Checked ? "1" : "0"),
                "autoBoot=" + (autoBoot.Checked ? "1" : "0"),
                "bootMode=" + bootMode.SelectedIndex.ToString(CultureInfo.InvariantCulture),
                "bootTarget=" + (bootTarget ?? "").Trim()
            });
        }

        private void ApplyQueuedCaptureOptions(string serialized)
        {
            Dictionary<string, string> values = ParseOperationOptions(serialized);
            int number;
            string value;
            if (values.TryGetValue("compress", out value) && int.TryParse(value, out number)) cmbCapCompress.SelectedIndex = Math.Max(0, Math.Min(cmbCapCompress.Items.Count - 1, number));
            if (values.TryGetValue("threads", out value) && int.TryParse(value, out number)) numCapThreads.Value = Math.Max(numCapThreads.Minimum, Math.Min(numCapThreads.Maximum, number));
            if (values.TryGetValue("threadsAuto", out value)) cmbCapThreadMode.SelectedIndex = value == "1" ? 0 : 1;
            else if (values.ContainsKey("threads")) cmbCapThreadMode.SelectedIndex = 1;
            if (values.TryGetValue("verify", out value)) chkCapVerify.Checked = value == "1";
            if (values.TryGetValue("integrity", out value)) chkCapIntegrity.Checked = value == "1";
            if (values.TryGetValue("exclusions", out value)) chkCapWimScript.Checked = value == "1";
            if (values.TryGetValue("bootable", out value)) chkCapBootable.Checked = value == "1";
            if (values.TryGetValue("purpose", out value) && int.TryParse(value, out number)) cmbCapPurpose.SelectedIndex = Math.Max(0, Math.Min(cmbCapPurpose.Items.Count - 1, number));
            if (values.TryGetValue("append", out value)) chkCapAppend.Checked = value == "1";
            if (values.TryGetValue("imageName", out value)) txtCapName.Text = value;
            txtCapDescription.Text = values.TryGetValue("imageDescription", out value) ? value : "";
            if (values.TryGetValue("exclusionContent", out value)) {
                string customPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wimscript_custom.ini");
                File.WriteAllText(customPath, Encoding.UTF8.GetString(Convert.FromBase64String(value)), new UTF8Encoding(false));
            }
            UpdateCaptureEngineControls();
        }

        private void EnqueueCurrentOperation()
        {
            string operation = null;
            string source = null;
            string target = null;
            string index = "";
            string engine = "";
            string options = "";
            if (tabControl.SelectedTab == tabCapture) {
                string[] captureMetadata;
                try {
                    captureMetadata = NormalizeCaptureMetadata(txtCapName.Text, txtCapDescription.Text);
                } catch (ArgumentException ex) {
                    MessageBox.Show(T("이미지 이름/설명을 확인하세요: ", "Check the image name/description: ") + ex.Message,
                        T("잘못된 이미지 메타데이터", "Invalid image metadata"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                operation = "capture";
                source = txtCapSrc.Text.Trim();
                target = txtCapOut.Text.Trim();
                engine = cmbCapEngine.SelectedIndex == 1 ? "wimlib" : "DISM";
                options = BuildCaptureQueueOptions(captureMetadata);
            } else if (tabControl.SelectedTab == tabSplit) {
                operation = "split";
                source = txtFile.Text.Trim();
                target = txtOut.Text.Trim();
                options = "sizeMB=" + GetSelectedSizeMB();
            } else if (tabControl.SelectedTab == tabConvert) {
                operation = "convert";
                source = txtConvSrc.Text.Trim();
                target = txtConvOut.Text.Trim();
                if (!TryGetConvertIndex(out index)) {
                    MessageBox.Show(T("현재 원본의 유효한 Index를 먼저 조회·선택하세요.", "Load and select a valid Index for the current source first."),
                        T("Index 선택 필요", "Index selection required"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                options = "mode=" + cmbConvMode.SelectedIndex;
                engine = "DISM";
            } else if (tabControl.SelectedTab == tabMount) {
                operation = "mount";
                source = txtMntWim.Text.Trim();
                target = txtMntDir.Text.Trim();
                int mountIndex;
                if (!TryGetMountIndex(out mountIndex)) {
                    MessageBox.Show(T("현재 원본의 유효한 Index를 먼저 조회·선택하세요.", "Load and select a valid Index for the current source first."),
                        T("Index 선택 필요", "Index selection required"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                index = mountIndex.ToString(CultureInfo.InvariantCulture);
                options = "readOnly=" + (chkMntReadOnly.Checked ? "1" : "0");
                engine = "DISM";
            } else {
                MessageBox.Show(T("대기열에 추가할 수 있는 작업은 캡처, 분할, 변환/추출 및 마운트입니다. 적용 작업은 적용 창에서 대기열에 추가하세요.",
                    "Queueable operations from this view are capture, split, convert/extract, and mount. Add apply tasks from the apply dialog."),
                    T("작업 종류 선택", "Unsupported queue context"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(target)) {
                MessageBox.Show(T("작업의 원본과 대상을 먼저 지정하세요.", "Set the operation's source and destination first."),
                    T("작업 정보 부족", "Missing operation details"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try {
                OperationRecord queued = EnqueueOperation(operation, source, target, index, engine, options);
                MessageBox.Show(T("작업을 로컬 대기열에 저장했습니다. 앱을 다시 시작해도 자동 실행되지 않습니다.\n작업 ID: ",
                    "Operation saved to the local queue. It will not run automatically after restart.\nTask ID: ") + queued.Id.Substring(0, 8),
                    T("대기열 추가", "Queued"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            } catch (Exception ex) {
                MessageBox.Show(T("대기열을 안전하게 저장하지 못했습니다: ", "Could not safely save the queue entry: ") + SanitizePersistentText(ex.Message),
                    T("저장 실패", "Save failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ResumeQueuedOperation(OperationRecord record)
        {
            if (record == null) return;
            if (record.State == "running" || record.State == "succeeded") {
                MessageBox.Show(T("실행 중 또는 성공한 작업은 재개할 수 없습니다.", "Running or completed tasks cannot be resumed."),
                    T("재개할 수 없음", "Cannot resume"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(T("작업 입력을 다시 불러오고 해당 화면을 엽니다. 작업은 자동 실행되지 않습니다. 시작 버튼을 누르면 모든 사전 점검과 위험 확인을 다시 거쳐야 합니다.\n\n불완전한 이전 작업이 남긴 출력/마운트 상태를 먼저 확인했습니까?",
                "This restores the inputs and opens the operation view; it does not execute the task. Pressing Start will repeat all preflight checks and confirmations.\n\nHave you checked for partial outputs or mount state left by the previous attempt?"),
                T("안전 재개 확인", "Confirm safe resume"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try {
                string source = UnprotectLocalPath(record.SourceProtected);
                string target = UnprotectLocalPath(record.TargetProtected);
                string options = UnprotectLocalPathContent(record.OptionsProtected);
                record.State = "queued";
                record.CompletedUtc = "";
                record.ResultSummary = "Inputs restored; awaiting explicit user start and fresh preflight.";
                SaveLocalData();
                resumedOperationRecordId = record.Id;
                if (record.Operation == "capture") {
                    txtCapSrc.Text = source;
                    txtCapOut.Text = target;
                    cmbCapEngine.SelectedIndex = string.Equals(record.Engine, "wimlib", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                    ApplyQueuedCaptureOptions(options);
                    tabControl.SelectedTab = tabCapture;
                } else if (record.Operation == "split") {
                    txtFile.Text = source;
                    txtOut.Text = target;
                    int sizeMB;
                    if (int.TryParse(options.Replace("sizeMB=", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out sizeMB)) {
                        for (int i = 0; i < cmbSize.Items.Count; i++) {
                            string[] sizeParts = Convert.ToString(cmbSize.Items[i], CultureInfo.InvariantCulture).Split(' ');
                            int listedSize;
                            if (sizeParts.Length > 0 && int.TryParse(sizeParts[0], out listedSize) && listedSize == sizeMB) {
                                cmbSize.SelectedIndex = i;
                                break;
                            }
                        }
                    }
                    tabControl.SelectedTab = tabSplit;
                } else if (record.Operation == "convert") {
                    txtConvSrc.Text = source;
                    txtConvOut.Text = target;
                    int mode;
                    if (int.TryParse(options.Replace("mode=", ""), out mode)) cmbConvMode.SelectedIndex = Math.Max(0, Math.Min(cmbConvMode.Items.Count - 1, mode));
                    preferredConvIndex = record.Index;
                    tabControl.SelectedTab = tabConvert;
                    BeginConvertImageIndexLoad();
                } else if (record.Operation == "mount") {
                    txtMntWim.Text = source;
                    txtMntDir.Text = target;
                    chkMntReadOnly.Checked = options.IndexOf("readOnly=1", StringComparison.OrdinalIgnoreCase) >= 0;
                    tabControl.SelectedTab = tabMount;
                    BeginMountImageIndexLoad();
                } else if (record.Operation == "apply") {
                    resumedApplySource = source;
                    resumedApplyTarget = target;
                    resumedApplyIndex = record.Index;
                    resumedApplyOptions = options;
                    txtCapOut.Text = source;
                    tabControl.SelectedTab = tabCapture;
                    BtnApplyImg_Click(btnApplyImg, EventArgs.Empty);
                } else {
                    resumedOperationRecordId = null;
                    MessageBox.Show(T("이 작업 유형은 이 버전에서 입력 복원 재개를 지원하지 않습니다.", "This operation type does not support input restoration in this version."),
                        T("재개 미지원", "Resume unsupported"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                MessageBox.Show(T("입력을 복원했습니다. 화면에서 원본/대상을 확인하고 필요한 Index를 다시 조회·선택한 뒤 시작 버튼을 누르세요. 작업은 자동 실행되지 않습니다.",
                    "Inputs restored. Verify the source/target, reload and select any required Index, then press Start. The task was not executed automatically."),
                    T("작업 재개 준비", "Task ready to resume"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            } catch (Exception ex) {
                resumedOperationRecordId = null;
                MessageBox.Show(T("저장된 작업을 복원하지 못했습니다. 현재 사용자 계정의 로컬 암호화 키 또는 원본 경로 접근을 확인하세요.\n",
                    "Could not restore the saved task. Check the current user's local encryption key and source-path access.\n") +
                    SanitizePersistentText(ex.Message),
                    T("복원 실패", "Restore failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void CompleteTrackedOperation(string recordId, string state, TimeSpan elapsed,
            string result, string outputPath)
        {
            if (string.IsNullOrEmpty(recordId) || localData == null) return;
            OperationRecord record = localData.Operations.FirstOrDefault(item =>
                string.Equals(item.Id, recordId, StringComparison.Ordinal));
            if (record == null) return;
            record.State = state;
            record.CompletedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            record.ElapsedMilliseconds = Math.Max(0, (long)elapsed.TotalMilliseconds);
            record.ResultSummary = SanitizePersistentText(result ?? "");
            SaveLocalData();
            if (string.Equals(activeOperationRecordId, recordId, StringComparison.Ordinal)) activeOperationRecordId = null;
            if (string.Equals(state, "succeeded", StringComparison.OrdinalIgnoreCase)) {
                string hashPath = outputPath;
                if (string.IsNullOrWhiteSpace(hashPath)) {
                    try { hashPath = UnprotectLocalPath(record.TargetProtected); } catch { }
                }
                if (!string.IsNullOrWhiteSpace(hashPath) && File.Exists(hashPath)) {
                    ThreadPool.QueueUserWorkItem(_ => {
                        string hash = null;
                        string error = null;
                        try {
                            using (SHA256 sha = SHA256.Create())
                            using (FileStream stream = new FileStream(hashPath, FileMode.Open, FileAccess.Read, FileShare.Read, 1048576)) {
                                hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
                            }
                        } catch (Exception ex) {
                            error = SanitizePersistentText(ex.Message);
                        }
                        lock (localDataLock) {
                            OperationRecord current = localData.Operations.FirstOrDefault(item =>
                                string.Equals(item.Id, recordId, StringComparison.Ordinal));
                            if (current != null) {
                                if (hash != null) current.Sha256 = hash;
                                else current.ResultSummary = SanitizePersistentText(
                                    (current.ResultSummary ?? "") + "; SHA-256 unavailable: " + error);
                                SaveLocalData();
                            }
                        }
                    });
                }
            }
        }

        private string AppendTrackedOperationResult(string recordId, string result)
        {
            if (string.IsNullOrEmpty(recordId) || localData == null) return "The capture operation record is unavailable.";
            try {
                lock (localDataLock) {
                    OperationRecord record = localData.Operations.FirstOrDefault(item =>
                        string.Equals(item.Id, recordId, StringComparison.Ordinal));
                    if (record == null) return "The capture operation record could not be found.";
                    record.ResultSummary = SanitizePersistentText(
                        (record.ResultSummary ?? "") + "; " + (result ?? ""));
                    SaveLocalData();
                }
                return null;
            } catch (Exception ex) {
                return SanitizePersistentText(ex.Message);
            }
        }

        private void CaptureOfflineInventoryAsync(string mountDirectory, bool drivers,
            Action<DismInventorySnapshot> onSuccess, Action<string> onFailure)
        {
            string query = drivers ? "/Get-Drivers" : "/Get-Packages";
            string kind = drivers ? "driver" : "package";
            ThreadPool.QueueUserWorkItem(_ => {
                string output = "";
                string error = null;
                int exitCode = -1;
                try {
                    ProcessStartInfo psi = new ProcessStartInfo {
                        FileName = "dism.exe",
                        Arguments = "/Image:" + QuoteCommandLineArgument(mountDirectory) + " " + query,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.Default,
                        StandardErrorEncoding = Encoding.Default,
                        CreateNoWindow = true
                    };
                    StringBuilder captured = new StringBuilder();
                    using (Process process = new Process { StartInfo = psi }) {
                        DataReceivedEventHandler collect = (sender, args) => {
                            if (!string.IsNullOrEmpty(args.Data)) lock (captured) captured.AppendLine(args.Data);
                        };
                        process.OutputDataReceived += collect;
                        process.ErrorDataReceived += collect;
                        process.Start();
                        process.BeginOutputReadLine();
                        process.BeginErrorReadLine();
                        process.WaitForExit();
                        process.WaitForExit();
                        exitCode = process.ExitCode;
                        lock (captured) output = captured.ToString();
                    }
                    if (exitCode != 0) throw new InvalidOperationException("DISM " + query + " failed with exit code " + exitCode.ToString(CultureInfo.InvariantCulture));
                    string pattern = drivers ? @"(?im)^\s*Published Name\s*:" : @"(?im)^\s*Package Identity\s*:";
                    MatchCollection entries = Regex.Matches(output, pattern);
                    string detailPattern = drivers
                        ? @"(?im)^\s*(Published Name|Original File Name)\s*:\s*(.+?)\s*$"
                        : @"(?im)^\s*(Package Identity|State)\s*:\s*(.+?)\s*$";
                    List<string> persistedEntries = new List<string>();
                    foreach (Match entry in Regex.Matches(output, detailPattern)) {
                        if (persistedEntries.Count >= 10000) break;
                        string value = SanitizePersistentText(entry.Groups[2].Value.Trim());
                        if (value.Length > 512) value = value.Substring(0, 512);
                        persistedEntries.Add(entry.Groups[1].Value + ": " + value);
                    }
                    DismInventorySnapshot snapshot = new DismInventorySnapshot {
                        EntryCount = entries.Count == 0 ? -1 : entries.Count,
                        ExitCode = exitCode,
                        InventoryText = output,
                        PersistedDetails = string.Join(Environment.NewLine, persistedEntries.ToArray())
                    };
                    using (SHA256 sha = SHA256.Create()) {
                        snapshot.Sha256 = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(output))).Replace("-", "").ToLowerInvariant();
                    }
                    this.BeginInvoke((MethodInvoker)delegate { if (onSuccess != null) onSuccess(snapshot); });
                } catch (Exception ex) {
                    error = SanitizePersistentText(ex.Message);
                    this.BeginInvoke((MethodInvoker)delegate { if (onFailure != null) onFailure("DISM " + query + " inventory failed: " + error); });
                }
            });
        }

        private void SetOperationInventorySummary(string recordId, bool before, DismInventorySnapshot snapshot)
        {
            if (string.IsNullOrEmpty(recordId) || snapshot == null || localData == null) return;
            lock (localDataLock) {
                OperationRecord record = localData.Operations.FirstOrDefault(item =>
                    string.Equals(item.Id, recordId, StringComparison.Ordinal));
                if (record == null) return;
                if (before) record.BeforeInventorySummary = snapshot.ToSummary();
                else record.AfterInventorySummary = snapshot.ToSummary();
                string protectedDetails = ProtectLocalPathContent(snapshot.PersistedDetails);
                if (before) record.BeforeInventoryDetailsProtected = protectedDetails;
                else record.AfterInventoryDetailsProtected = protectedDetails;
                SaveLocalData();
            }
        }

        private void EnsureBuiltInCaptureProfiles()
        {
            if (localData == null) localData = new LocalData();
            if (localData.CaptureProfiles == null) localData.CaptureProfiles = new List<CaptureProfile>();
            if (!localData.CaptureProfiles.Any(profile => profile.IsBuiltIn &&
                string.Equals(profile.Name, "Default", StringComparison.OrdinalIgnoreCase))) {
                localData.CaptureProfiles.Add(new CaptureProfile {
                    Name = "Default",
                    EngineIndex = 0,
                    CompressionIndex = 0,
                    Threads = Math.Max(1, captureProcessorCount),
                    AutoThreads = true,
                    Integrity = true,
                    Verify = false,
                    Exclusions = true,
                    Bootable = false,
                    PurposeIndex = 1,
                    ImageName = "CapturedImage",
                    ImageDescription = "",
                    ExclusionProtected = ProtectLocalPathContent(GetDefaultWimScriptContent()),
                    IsBuiltIn = true
                });
            }
            if (!localData.CaptureProfiles.Any(profile => profile.IsBuiltIn &&
                string.Equals(profile.Name, "Deployment safe", StringComparison.OrdinalIgnoreCase))) {
                localData.CaptureProfiles.Add(new CaptureProfile {
                    Name = "Deployment safe",
                    EngineIndex = 0,
                    CompressionIndex = 0,
                    Threads = Math.Max(1, captureProcessorCount),
                    AutoThreads = true,
                    Integrity = true,
                    Verify = true,
                    Exclusions = true,
                    Bootable = false,
                    PurposeIndex = 0,
                    ImageName = "CapturedImage",
                    ImageDescription = "",
                    ExclusionProtected = ProtectLocalPathContent(GetDefaultWimScriptContent()),
                    IsBuiltIn = true
                });
            }
        }

        private static string ProtectLocalPathContent(string content)
        {
            byte[] plain = Encoding.UTF8.GetBytes(content ?? "");
            return Convert.ToBase64String(ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser));
        }

        private static string UnprotectLocalPathContent(string protectedContent)
        {
            if (string.IsNullOrEmpty(protectedContent)) return GetDefaultWimScriptContent();
            byte[] encrypted = Convert.FromBase64String(protectedContent);
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser));
        }

        private CaptureProfile ReadCaptureProfileFromControls(string name, bool isBuiltIn)
        {
            string customPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wimscript_custom.ini");
            string exclusionContent = File.Exists(customPath)
                ? File.ReadAllText(customPath, Encoding.UTF8)
                : GetDefaultWimScriptContent();
            return new CaptureProfile {
                Name = name,
                ImageName = txtCapName.Text.Trim(),
                ImageDescription = txtCapDescription.Text.Trim(),
                EngineIndex = cmbCapEngine.SelectedIndex,
                CompressionIndex = cmbCapCompress.SelectedIndex,
                Threads = (int)numCapThreads.Value,
                AutoThreads = cmbCapThreadMode.SelectedIndex == 0,
                Verify = chkCapVerify.Checked,
                Integrity = chkCapIntegrity.Checked,
                Exclusions = chkCapWimScript.Checked,
                Bootable = chkCapBootable.Checked,
                PurposeIndex = cmbCapPurpose.SelectedIndex,
                ExclusionProtected = ProtectLocalPathContent(exclusionContent),
                IsBuiltIn = isBuiltIn
            };
        }

        private void ApplyCaptureProfile(CaptureProfile profile)
        {
            if (profile == null) return;
            cmbCapEngine.SelectedIndex = Math.Max(0, Math.Min(cmbCapEngine.Items.Count - 1, profile.EngineIndex));
            cmbCapCompress.SelectedIndex = Math.Max(0, Math.Min(cmbCapCompress.Items.Count - 1, profile.CompressionIndex));
            numCapThreads.Value = Math.Max(numCapThreads.Minimum, Math.Min(numCapThreads.Maximum, profile.Threads));
            cmbCapThreadMode.SelectedIndex = profile.AutoThreads.HasValue ? (profile.AutoThreads.Value ? 0 : 1) : 1;
            chkCapVerify.Checked = profile.Verify;
            chkCapIntegrity.Checked = profile.Integrity;
            chkCapWimScript.Checked = profile.Exclusions;
            chkCapBootable.Checked = profile.Bootable;
            cmbCapPurpose.SelectedIndex = Math.Max(0, Math.Min(cmbCapPurpose.Items.Count - 1, profile.PurposeIndex));
            if (profile.ImageName != null) txtCapName.Text = profile.ImageName;
            if (profile.ImageDescription != null) txtCapDescription.Text = profile.ImageDescription;
            if (!string.IsNullOrEmpty(profile.ExclusionProtected)) {
                string customPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wimscript_custom.ini");
                File.WriteAllText(customPath, UnprotectLocalPathContent(profile.ExclusionProtected), new UTF8Encoding(false));
            }
            UpdateCaptureEngineControls();
            cmbCapPreset.SelectedIndex = 0;
        }

        private void ShowCaptureProfiles()
        {
            EnsureBuiltInCaptureProfiles();
            Form form = new Form {
                Text = T("캡처 프로필 관리", "Capture profile manager"),
                Size = new Size(520, 195),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false
            };
            Label label = new Label { Location = new Point(14, 14), Size = new Size(120, 22), Text = T("프로필 선택:", "Select profile:") };
            ComboBox profiles = new ComboBox { Location = new Point(136, 12), Size = new Size(350, 24), DropDownStyle = ComboBoxStyle.DropDownList };
            Action refresh = () => {
                profiles.Items.Clear();
                foreach (CaptureProfile profile in localData.CaptureProfiles) {
                    profiles.Items.Add((profile.IsBuiltIn ? T("[기본 제공] ", "[Built-in] ") : "") + profile.Name);
                }
                if (profiles.Items.Count > 0) profiles.SelectedIndex = 0;
            };
            refresh();
            Button load = new Button { Location = new Point(14, 55), Size = new Size(105, 30), Text = T("불러오기", "Load") };
            Button save = new Button { Location = new Point(124, 55), Size = new Size(105, 30), Text = T("현재 저장", "Save current") };
            Button duplicate = new Button { Location = new Point(234, 55), Size = new Size(105, 30), Text = T("복제", "Duplicate") };
            Button delete = new Button { Location = new Point(344, 55), Size = new Size(105, 30), Text = T("삭제", "Delete") };
            Button close = new Button { Location = new Point(381, 112), Size = new Size(105, 30), Text = T("닫기", "Close"), DialogResult = DialogResult.Cancel };
            Func<CaptureProfile> selectedProfile = () => {
                int index = profiles.SelectedIndex;
                return index >= 0 && index < localData.CaptureProfiles.Count ? localData.CaptureProfiles[index] : null;
            };
            load.Click += (s, e) => {
                CaptureProfile profile = selectedProfile();
                if (profile == null) return;
                try {
                    ApplyCaptureProfile(profile);
                    SaveLocalData();
                    MessageBox.Show(T("프로필을 현재 캡처 설정에 적용했습니다. 실행은 별도로 시작해야 합니다.",
                        "Profile loaded into the capture settings. Start capture separately when ready."),
                        T("프로필 적용", "Profile loaded"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                } catch (Exception ex) {
                    MessageBox.Show(T("프로필을 적용하지 못했습니다: ", "Could not apply profile: ") + SanitizePersistentText(ex.Message),
                        T("프로필 오류", "Profile error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            save.Click += (s, e) => {
                string name = PromptForProfileName(T("현재 설정을 저장할 프로필 이름을 입력하세요.", "Name this capture profile."),
                    T("현재 설정 저장", "Save current profile"));
                if (string.IsNullOrWhiteSpace(name)) return;
                CaptureProfile existing = localData.CaptureProfiles.FirstOrDefault(item =>
                    string.Equals(item.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
                if (existing != null && existing.IsBuiltIn) {
                    MessageBox.Show(T("기본 제공 프로필은 덮어쓸 수 없습니다. 다른 이름을 사용하세요.", "Built-in profiles cannot be overwritten. Use another name."),
                        T("이름 사용 중", "Name reserved"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                CaptureProfile profile = ReadCaptureProfileFromControls(name.Trim(), false);
                if (existing != null) localData.CaptureProfiles.Remove(existing);
                localData.CaptureProfiles.Add(profile);
                SaveLocalData();
                refresh();
            };
            duplicate.Click += (s, e) => {
                CaptureProfile source = selectedProfile();
                if (source == null) return;
                string name = PromptForProfileName(source.Name + " copy", T("프로필 복제", "Duplicate profile"));
                if (string.IsNullOrWhiteSpace(name)) return;
                if (localData.CaptureProfiles.Any(item => string.Equals(item.Name, name.Trim(), StringComparison.OrdinalIgnoreCase))) {
                    MessageBox.Show(T("같은 이름의 프로필이 이미 있습니다.", "A profile with that name already exists."),
                        T("중복 이름", "Duplicate name"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                CaptureProfile copy = new CaptureProfile {
                    Name = name.Trim(), EngineIndex = source.EngineIndex, CompressionIndex = source.CompressionIndex,
                    ImageName = source.ImageName, ImageDescription = source.ImageDescription,
                    Threads = source.Threads, AutoThreads = source.AutoThreads, Verify = source.Verify, Integrity = source.Integrity,
                    Exclusions = source.Exclusions, Bootable = source.Bootable, PurposeIndex = source.PurposeIndex,
                    ExclusionProtected = source.ExclusionProtected, IsBuiltIn = false
                };
                localData.CaptureProfiles.Add(copy);
                SaveLocalData();
                refresh();
            };
            delete.Click += (s, e) => {
                CaptureProfile profile = selectedProfile();
                if (profile == null) return;
                if (profile.IsBuiltIn) {
                    MessageBox.Show(T("기본 제공 프로필은 삭제할 수 없습니다.", "Built-in profiles cannot be deleted."),
                        T("삭제 불가", "Cannot delete"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                if (MessageBox.Show(T("선택한 프로필을 삭제하시겠습니까?", "Delete the selected profile?"),
                    T("프로필 삭제", "Delete profile"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                localData.CaptureProfiles.Remove(profile);
                SaveLocalData();
                refresh();
            };
            form.Controls.Add(label);
            form.Controls.Add(profiles);
            form.Controls.Add(load);
            form.Controls.Add(save);
            form.Controls.Add(duplicate);
            form.Controls.Add(delete);
            form.Controls.Add(close);
            form.CancelButton = close;
            ApplyThemeToForm(form);
            form.ShowDialog(this);
        }

        private string PromptForProfileName(string initialValue, string title)
        {
            Form prompt = new Form {
                Text = title,
                Size = new Size(390, 135),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false
            };
            TextBox input = new TextBox { Location = new Point(12, 12), Size = new Size(350, 23), Text = initialValue ?? "" };
            Button ok = new Button { Location = new Point(160, 50), Size = new Size(95, 28), Text = T("확인", "OK"), DialogResult = DialogResult.OK };
            Button cancel = new Button { Location = new Point(265, 50), Size = new Size(95, 28), Text = T("취소", "Cancel"), DialogResult = DialogResult.Cancel };
            prompt.Controls.Add(input);
            prompt.Controls.Add(ok);
            prompt.Controls.Add(cancel);
            prompt.AcceptButton = ok;
            prompt.CancelButton = cancel;
            ApplyThemeToForm(prompt);
            return prompt.ShowDialog(this) == DialogResult.OK ? input.Text.Trim() : null;
        }

        // Button Click Event Handlers
        private void BtnWimInfo_Click(object sender, EventArgs e)
        {
            bool highlightLatest = highlightLatestCaptureIndexInInfo;
            highlightLatestCaptureIndexInInfo = false;
            string wimPath = txtFile.Text;
            if (!File.Exists(wimPath)) {
                MessageBox.Show("지정한 WIM/ESD 파일을 찾을 수 없습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            btnInfo.Enabled = false;
            txtLog.AppendText("DISM 이미지 정보 조회 중...\r\n");

            ThreadPool.QueueUserWorkItem(state => {
                string output = "";
                string errMsg = null;
                try {
                    ProcessStartInfo psi = new ProcessStartInfo {
                        FileName = "dism.exe",
                        Arguments = string.Format("/Get-WimInfo /WimFile:\"{0}\"", wimPath),
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.Default,
                        StandardErrorEncoding = Encoding.Default,
                        CreateNoWindow = true
                    };
                    string error;
                    int exitCode = RunProcessAndCapture(psi, out output, out error);
                    if (exitCode != 0) {
                        throw new InvalidOperationException(BuildWimInfoFailure(exitCode, output, error));
                    }
                    if (ParseWimImageIndexes(output).Count == 0) {
                        throw new InvalidOperationException(T("이미지 인덱스가 없거나 DISM 출력에서 확인할 수 없습니다.", "No image indexes were found in the DISM output."));
                    }
                } catch (Exception ex) {
                    errMsg = ex.Message;
                }

                this.BeginInvoke((MethodInvoker)delegate {
                    btnInfo.Enabled = true;
                    if (errMsg != null) {
                        MessageBox.Show("이미지 정보를 읽는 중 오류가 발생했습니다: " + errMsg, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    Form infoForm = new Form {
                        Text = T("WIM/ESD 이미지 내부 에디션 정보", "WIM/ESD Image Edition Info"),
                        Size = new Size(640, 520),
                        StartPosition = FormStartPosition.CenterParent
                    };

                    ListView lvIndexes = new ListView {
                        Dock = DockStyle.Top,
                        Height = 150,
                        View = View.Details,
                        FullRowSelect = true,
                        HideSelection = false,
                        GridLines = true
                    };
                    lvIndexes.Columns.Add("Index", 60);
                    lvIndexes.Columns.Add(T("에디션 / 이름", "Edition / Name"), 380);
                    lvIndexes.Columns.Add(T("크기", "Size"), 150);

                    string curIdx = null;
                    string curName = "";
                    string curSize = "";
                    foreach (string rawLine in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) {
                        string line = rawLine.Trim();
                        Match mIdx = Regex.Match(line, @"^(?:Index|인덱스)\s*:\s*(\d+)", RegexOptions.IgnoreCase);
                        if (mIdx.Success) {
                            if (curIdx != null) {
                                lvIndexes.Items.Add(new ListViewItem(new[] { curIdx, curName, curSize }));
                            }
                            curIdx = mIdx.Groups[1].Value;
                            curName = "";
                            curSize = "";
                            continue;
                        }
                        Match mName = Regex.Match(line, @"^(?:Name|이름)\s*:\s*(.+)$", RegexOptions.IgnoreCase);
                        if (mName.Success) { curName = mName.Groups[1].Value.Trim(); continue; }
                        Match mSize = Regex.Match(line, @"^(?:Size|크기)\s*:\s*(.+)$", RegexOptions.IgnoreCase);
                        if (mSize.Success) { curSize = mSize.Groups[1].Value.Trim(); continue; }
                    }
                    if (curIdx != null) {
                        lvIndexes.Items.Add(new ListViewItem(new[] { curIdx, curName, curSize }));
                    }
                    if (highlightLatest) {
                        if (lvIndexes.Items.Count > 0) {
                            ListViewItem latest = lvIndexes.Items[lvIndexes.Items.Count - 1];
                            latest.Selected = true;
                            latest.Focused = true;
                            latest.EnsureVisible();
                            infoForm.Text = T("캡처 결과 - 마지막 Index/에디션 확인", "Capture result - latest index/edition");
                            txtLog.AppendText(string.Format(T("캡처 결과 Index 확인: Index {0} - {1}\r\n", "Capture result index: Index {0} - {1}\r\n"),
                                latest.SubItems[0].Text, latest.SubItems[1].Text));
                        } else {
                            MessageBox.Show(T("캡처 결과 파일은 생성되었지만 DISM에서 Index 목록을 읽지 못했습니다. 원본 정보 출력에서 오류를 확인하세요.",
                                "The capture file was created, but DISM did not return an index list. Check the image information output for details."),
                                T("Index 확인 실패", "Index lookup failed"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                    }

                    Action applySelectedIndex = () => {
                        if (lvIndexes.SelectedItems.Count == 0) return;
                        string selIdx = lvIndexes.SelectedItems[0].SubItems[0].Text;
                        txtConvSrc.Text = wimPath;
                        cmbConvMode.SelectedIndex = 2;
                        AutoSetConvertOutPath(wimPath);
                        preferredConvIndex = selIdx;
                        BeginConvertImageIndexLoad();
                        tabControl.SelectedIndex = 2;
                        infoForm.Close();
                    };

                    lvIndexes.DoubleClick += (s2, e2) => applySelectedIndex();

                    Panel bottomBar = new Panel { Dock = DockStyle.Bottom, Height = 38 };
                    Button btnUseIndex = new Button { Location = new Point(10, 6), Size = new Size(225, 26), Text = T("선택한 Index를 추출 탭에 적용", "Use Selected Index in Convert Tab") };
                    btnUseIndex.Click += (s2, e2) => applySelectedIndex();

                    Button btnDeleteIndex = new Button { Location = new Point(245, 6), Size = new Size(220, 26), Text = T("선택한 Index 삭제 (/Delete-Image)", "Delete Selected Index"), BackColor = Color.LightCoral };
                    btnDeleteIndex.Click += (s2, e2) => {
                        if (lvIndexes.SelectedItems.Count == 0) {
                            MessageBox.Show(T("삭제할 Index를 먼저 선택하세요.", "Please select an Index first."), T("안내", "Info"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                            return;
                        }
                        if (!wimPath.EndsWith(".wim", StringComparison.OrdinalIgnoreCase)) {
                            MessageBox.Show(T("DISM /Delete-Image는 .wim 파일만 지원합니다.", "DISM /Delete-Image only supports .wim files."), T("안내", "Info"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                        string selIdx = lvIndexes.SelectedItems[0].SubItems[0].Text;
                        string selName = lvIndexes.SelectedItems[0].SubItems[1].Text;
                        if (MessageBox.Show(string.Format(T("정말로 Index {0} ({1}) 이미지를 영구 삭제하시겠습니까?", "Delete Index {0} ({1}) permanently?"), selIdx, selName),
                            T("에디션 삭제 확인", "Confirm Delete"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

                        infoForm.Close();
                        string delArgs = string.Format("/Delete-Image /ImageFile:\"{0}\" /Index:{1}", wimPath, selIdx);
                        txtLog.AppendText("===========================================\r\n");
                        txtLog.AppendText(string.Format("WIM 에디션 삭제 시작: {0} (Index {1})\r\n", wimPath, selIdx));
                        RunDismAsync(delArgs, txtLog, prgSplit, lblSplitProgress, btnStopSplit, "Index 삭제", elapsed => {
                            lastSummaryPath = "";
                            UpdatePreview();
                            txtLog.AppendText(string.Format("성공: Index {0} 삭제 완료! (소요: {1})\r\n", selIdx, FormatElapsed(elapsed)));
                            LogToFile("Index 삭제 성공: " + wimPath + " (Index " + selIdx + ")");
                            MessageBox.Show(string.Format("Index {0} ({1}) 삭제가 완료되었습니다.", selIdx, selName), "성공", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        });
                    };

                    Button btnSaveInfo = new Button { Location = new Point(475, 6), Size = new Size(140, 26), Text = T("정보 저장 (.txt)", "Save Report (.txt)") };
                    btnSaveInfo.Click += (s2, e2) => {
                        SaveFileDialog sd = new SaveFileDialog {
                            Filter = "텍스트 파일 (*.txt)|*.txt",
                            FileName = Path.GetFileNameWithoutExtension(wimPath) + "_WimInfo.txt"
                        };
                        if (sd.ShowDialog() == DialogResult.OK) {
                            File.WriteAllText(sd.FileName, output, Encoding.UTF8);
                            MessageBox.Show(T("WIM 정보가 저장되었습니다.\n", "WIM report saved.\n") + sd.FileName, T("저장 완료", "Saved"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                    };

                    bottomBar.Controls.Add(btnUseIndex);
                    bottomBar.Controls.Add(btnDeleteIndex);
                    bottomBar.Controls.Add(btnSaveInfo);

                    TextBox txtInfo = new TextBox {
                        Dock = DockStyle.Fill,
                        Multiline = true,
                        ReadOnly = true,
                        ScrollBars = ScrollBars.Both,
                        Font = new Font("굴림체", 9),
                        Text = output
                    };

                    infoForm.Controls.Add(txtInfo);
                    infoForm.Controls.Add(lvIndexes);
                    infoForm.Controls.Add(bottomBar);
                    ApplyThemeToForm(infoForm);
                    infoForm.ShowDialog(this);
                });
            });
        }

        private void BtnUsb_Click(object sender, EventArgs e)
        {
            try {
                DriveInfo[] drives = DriveInfo.GetDrives();
                DriveInfo targetDrive = null;
                foreach (DriveInfo d in drives) {
                    if (d.DriveType == DriveType.Removable && d.IsReady) {
                        if (d.DriveFormat.Equals("FAT32", StringComparison.OrdinalIgnoreCase)) {
                            targetDrive = d;
                            break;
                        }
                    }
                }

                if (targetDrive != null) {
                    string sourcesDir = Path.Combine(targetDrive.RootDirectory.FullName, "sources");
                    if (!Directory.Exists(sourcesDir)) Directory.CreateDirectory(sourcesDir);
                    txtOut.Text = sourcesDir;
                    MessageBox.Show(string.Format("FAT32 USB 드라이브를 감지했습니다!\n출력 경로: {0}", sourcesDir), "USB 감지 성공", MessageBoxButtons.OK, MessageBoxIcon.Information);
                } else {
                    MessageBox.Show("연결된 FAT32 포맷의 이동식 USB 드라이브를 찾을 수 없습니다.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            } catch (Exception ex) {
                MessageBox.Show("USB 감지 중 오류 발생: " + ex.Message, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private int CleanupTempDirs()
        {
            int removed = 0;
            try {
                string tempRoot = Path.GetTempPath();
                foreach (string d in Directory.GetDirectories(tempRoot, "WimSplitter_Stage_*")) {
                    try { Directory.Delete(d, true); removed++; } catch { }
                }
                foreach (string d in Directory.GetDirectories(tempRoot, "WimSplitter_ESD_*")) {
                    try { Directory.Delete(d, true); removed++; } catch { }
                }
                foreach (string f in Directory.GetFiles(tempRoot, "wims_dp_*.txt")) {
                    try { File.Delete(f); removed++; } catch { }
                }
            } catch { }
            return removed;
        }

        private void BtnOptions_Click(object sender, EventArgs e)
        {
            Form optForm = new Form {
                Text = T("고급 설정 (DISM / 절전 / 임시파일 / 로그)", "Advanced Options"),
                Size = new Size(470, 325),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false
            };

            Label lScratch = new Label { Location = new Point(15, 18), Size = new Size(430, 20), Text = T("DISM 임시 작업 폴더 (/ScratchDir, 비워두면 시스템 기본값 사용):", "DISM ScratchDir (leave empty for system default):") };
            TextBox tScratch = new TextBox { Location = new Point(15, 42), Size = new Size(305, 23), Text = scratchDir };
            Button bScratchBrowse = new Button { Location = new Point(326, 40), Size = new Size(60, 26), Text = T("찾기", "Browse") };
            Button bScratchClear = new Button { Location = new Point(390, 40), Size = new Size(55, 26), Text = T("초기화", "Clear") };
            bScratchBrowse.Click += (s2, e2) => {
                FolderBrowserDialog d = new FolderBrowserDialog { Description = T("DISM 임시 작업 폴더(/ScratchDir)를 선택하세요.", "Select DISM ScratchDir folder.") };
                if (Directory.Exists(tScratch.Text)) d.SelectedPath = tScratch.Text;
                if (d.ShowDialog() == DialogResult.OK) tScratch.Text = d.SelectedPath;
            };
            bScratchClear.Click += (s2, e2) => tScratch.Text = "";

            CheckBox cSleep = new CheckBox { Location = new Point(15, 78), Size = new Size(430, 23), Text = T("장시간 작업 중 PC 절전 모드 방지 (SetThreadExecutionState)", "Prevent PC sleep during tasks"), Checked = preventSleep };
            CheckBox cDebug = new CheckBox { Location = new Point(15, 106), Size = new Size(430, 23), Text = T("상세 디버그 로그 (실행되는 DISM 명령줄 전체 기록)", "Verbose debug log (log full DISM command line)"), Checked = debugLog };
            CheckBox cCleanTemp = new CheckBox { Location = new Point(15, 134), Size = new Size(430, 23), Text = T("작업 완료 및 종료 시 임시 폴더(WimSplitter_*) 자동 정리", "Auto-clean temp folders on completion/exit"), Checked = autoCleanTemp };
            CheckBox cAutoDismount = new CheckBox { Location = new Point(15, 162), Size = new Size(430, 23), Text = T("작업 완료 후 마운트된 ISO 자동 해제 (Auto-Dismount)", "Auto-dismount mounted ISO on task completion"), Checked = autoDismountIso };

            Button bCleanNow = new Button { Location = new Point(15, 198), Size = new Size(210, 32), Text = T("임시 파일 지금 정리", "Clean Temp Files Now") };
            bCleanNow.Click += (s2, e2) => {
                int cnt = CleanupTempDirs();
                MessageBox.Show(string.Format(T("임시 항목 {0}개를 정리했습니다.", "Cleaned {0} temporary items."), cnt), T("정리 완료", "Cleaned"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            Button bReset = new Button { Location = new Point(235, 198), Size = new Size(210, 32), Text = T("설정 기본값 복원", "Reset to Defaults") };
            bReset.Click += (s2, e2) => {
                if (MessageBox.Show(T("모든 사용자 설정을 초기 기본값으로 되돌리시겠습니까?", "Reset all settings to defaults?"), T("초기화 확인", "Confirm Reset"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                scratchDir = "";
                preventSleep = true;
                debugLog = false;
                autoCleanTemp = true;
                autoDismountIso = false;
                chkHighPriority.Checked = false;
                chkOpenFolder.Checked = true;
                chkGenChecksum.Checked = true;
                chkAutoVerify.Checked = false;
                chkStageLocalSsd.Checked = false;
                cmbCapEngine.SelectedIndex = 0;
                cmbCapThreadMode.SelectedIndex = 0;
                numCapThreads.Value = Math.Max(1, Math.Min((int)numCapThreads.Maximum, captureProcessorCount));
                UpdateCaptureEngineControls();
                chkBeepOnDone.Checked = false;
                chkShutdownOnDone.Checked = false;
                if (cmbSize.Items.Count > 0) cmbSize.SelectedIndex = 0;
                tScratch.Text = "";
                cSleep.Checked = true;
                cDebug.Checked = false;
                cCleanTemp.Checked = true;
                cAutoDismount.Checked = false;
                try {
                    string iniPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WimSplitter.ini");
                    if (File.Exists(iniPath)) File.Delete(iniPath);
                } catch { }
                MessageBox.Show(T("기본값으로 복원되었습니다.", "Settings restored to defaults."), T("완료", "Done"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            Button bSave = new Button { Location = new Point(15, 240), Size = new Size(430, 34), Text = T("설정 저장", "Save Settings"), BackColor = Color.LightSkyBlue };
            bSave.Click += (s2, e2) => {
                string sDir = tScratch.Text.Trim();
                if (!string.IsNullOrEmpty(sDir) && !Directory.Exists(sDir)) {
                    MessageBox.Show(T("지정한 ScratchDir 폴더가 존재하지 않습니다.", "Specified ScratchDir folder does not exist."), T("오류", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                scratchDir = sDir;
                preventSleep = cSleep.Checked;
                debugLog = cDebug.Checked;
                autoCleanTemp = cCleanTemp.Checked;
                autoDismountIso = cAutoDismount.Checked;
                SaveSettings();
                optForm.Close();
            };

            optForm.Controls.Add(lScratch); optForm.Controls.Add(tScratch);
            optForm.Controls.Add(bScratchBrowse); optForm.Controls.Add(bScratchClear);
            optForm.Controls.Add(cSleep); optForm.Controls.Add(cDebug);
            optForm.Controls.Add(cCleanTemp); optForm.Controls.Add(cAutoDismount);
            optForm.Controls.Add(bCleanNow); optForm.Controls.Add(bReset); optForm.Controls.Add(bSave);
            ApplyThemeToForm(optForm);
            optForm.ShowDialog(this);
        }

        private void BtnVerifyHash_Click(object sender, EventArgs e)
        {
            if (isTaskRunning) {
                MessageBox.Show(T("이미 다른 작업이 진행 중입니다.", "Another task is already running."), T("안내", "Info"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Form hashForm = new Form {
                Text = T("해시 무결성 검증 및 단일 파일 비교기", "Hash Verifier & File Hash Comparator"),
                Size = new Size(515, 280),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false
            };

            Button bBatch = new Button { Location = new Point(15, 14), Size = new Size(470, 34), Text = T("분할 체크섬(.checksum.sha256) 일괄 검증...", "Verify .checksum.sha256 Batch File..."), BackColor = Color.LightSkyBlue };
            bBatch.Click += (s2, e2) => {
                OpenFileDialog dlg = new OpenFileDialog {
                    Filter = "SHA-256 체크섬 파일 (*.checksum.sha256;*.sha256)|*.checksum.sha256;*.sha256|모든 파일 (*.*)|*.*",
                    InitialDirectory = Directory.Exists(txtOut.Text) ? txtOut.Text : AppDomain.CurrentDomain.BaseDirectory
                };
                if (dlg.ShowDialog() != DialogResult.OK) return;
                hashForm.Close();
                VerifyChecksumFileAsync(dlg.FileName, (allOk, summary) => {
                    MessageBox.Show(summary, "SHA-256 무결성 검증 결과", MessageBoxButtons.OK, allOk ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                });
            };

            Label lSingle = new Label { Location = new Point(15, 60), Size = new Size(340, 20), Text = T("단일 파일 빠른 해시 계산 및 비교:", "Single File Hash Calculator & Comparator:") };
            ComboBox cmbAlgo = new ComboBox { Location = new Point(365, 57), Size = new Size(120, 23), DropDownStyle = ComboBoxStyle.DropDownList };
            cmbAlgo.Items.AddRange(new object[] { "SHA-256", "SHA-1", "MD5" });
            cmbAlgo.SelectedIndex = 0;

            TextBox tFile = new TextBox { Location = new Point(15, 86), Size = new Size(385, 23), Text = File.Exists(txtFile.Text) ? txtFile.Text : "" };
            Button bBrowse = new Button { Location = new Point(406, 84), Size = new Size(79, 26), Text = T("찾기", "Browse") };
            bBrowse.Click += (s2, e2) => {
                OpenFileDialog d = new OpenFileDialog { Filter = "모든 파일 (*.*)|*.*" };
                if (d.ShowDialog() == DialogResult.OK) tFile.Text = d.FileName;
            };

            Label lExp = new Label { Location = new Point(15, 118), Size = new Size(125, 22), Text = T("기대 해시(선택):", "Expected (opt):") };
            TextBox tExp = new TextBox { Location = new Point(142, 116), Size = new Size(343, 23), Text = "" };

            Label lAct = new Label { Location = new Point(15, 148), Size = new Size(125, 22), Text = T("계산된 해시:", "Calculated:") };
            TextBox tAct = new TextBox { Location = new Point(142, 146), Size = new Size(275, 23), ReadOnly = true };
            Button bCopy = new Button { Location = new Point(422, 144), Size = new Size(63, 26), Text = T("복사", "Copy") };
            bCopy.Click += (s2, e2) => {
                if (!string.IsNullOrEmpty(tAct.Text)) {
                    try { Clipboard.SetText(tAct.Text); } catch { }
                }
            };

            Button bCalc = new Button { Location = new Point(15, 186), Size = new Size(470, 34), Text = T("단일 파일 해시 계산 및 비교 실행", "Calculate & Compare Hash"), BackColor = Color.LightGreen };
            bCalc.Click += (s2, e2) => {
                if (!File.Exists(tFile.Text)) { MessageBox.Show(T("대상 파일을 찾을 수 없습니다.", "Target file not found."), T("오류", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
                bCalc.Enabled = false;
                tAct.Text = T("계산 중...", "Calculating...");
                string target = tFile.Text;
                string expected = tExp.Text.Trim().ToLower();
                int algoIdx = cmbAlgo.SelectedIndex;
                ThreadPool.QueueUserWorkItem(st => {
                    string actual = "";
                    string err = null;
                    try {
                        using (HashAlgorithm ha = (algoIdx == 1) ? (HashAlgorithm)SHA1.Create() : (algoIdx == 2 ? (HashAlgorithm)MD5.Create() : (HashAlgorithm)SHA256.Create()))
                        using (FileStream fs = new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.Read, 1048576)) {
                            actual = BitConverter.ToString(ha.ComputeHash(fs)).Replace("-", "").ToLower();
                        }
                    } catch (Exception ex) { err = ex.Message; }
                    this.BeginInvoke((MethodInvoker)delegate {
                        bCalc.Enabled = true;
                        if (err != null) { tAct.Text = err; return; }
                        tAct.Text = actual;
                        if (!string.IsNullOrEmpty(expected)) {
                            bool match = (actual == expected);
                            MessageBox.Show(match ? T("기대 해시값과 정확히 일치합니다!", "Hash matches expected value!") : T("해시값이 일치하지 않습니다!", "Hash does NOT match!"),
                                T("해시 비교 결과", "Hash Compare Result"), MessageBoxButtons.OK, match ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                        }
                    });
                });
            };

            hashForm.Controls.Add(bBatch);
            hashForm.Controls.Add(lSingle); hashForm.Controls.Add(cmbAlgo);
            hashForm.Controls.Add(tFile); hashForm.Controls.Add(bBrowse);
            hashForm.Controls.Add(lExp); hashForm.Controls.Add(tExp);
            hashForm.Controls.Add(lAct); hashForm.Controls.Add(tAct); hashForm.Controls.Add(bCopy);
            hashForm.Controls.Add(bCalc);
            ApplyThemeToForm(hashForm);
            hashForm.ShowDialog(this);
        }

        private void VerifyChecksumFileAsync(string checksumFile, Action<bool, string> onDone)
        {
            string baseDir = Path.GetDirectoryName(checksumFile);
            string[] lines = File.ReadAllLines(checksumFile, Encoding.UTF8);

            txtLog.AppendText("===========================================\r\n");
            txtLog.AppendText("SHA-256 무결성 검증 시작: " + checksumFile + "\r\n");
            SetTaskRunningState(true, null);
            StartAnimation(prgSplit, lblSplitProgress, "SHA-256 검증");

            ThreadPool.QueueUserWorkItem(state => {
                int okCount = 0;
                int failCount = 0;
                int missingCount = 0;
                StringBuilder report = new StringBuilder();

                using (SHA256 sha = SHA256.Create()) {
                    foreach (string raw in lines) {
                        string line = raw.Trim();
                        if (string.IsNullOrEmpty(line)) continue;
                        Match m = Regex.Match(line, @"^([0-9a-fA-F]{64})\s+\*?(.+)$");
                        if (!m.Success) continue;

                        string expected = m.Groups[1].Value.ToLower();
                        string fileName = m.Groups[2].Value.Trim();
                        string fullPath = Path.Combine(baseDir, fileName);

                        if (!File.Exists(fullPath)) {
                            missingCount++;
                            report.AppendLine("[누락] " + fileName);
                            continue;
                        }
                        using (FileStream fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 1048576)) {
                            byte[] hash = sha.ComputeHash(fs);
                            string actual = BitConverter.ToString(hash).Replace("-", "").ToLower();
                            if (actual == expected) {
                                okCount++;
                                report.AppendLine("[일치] " + fileName);
                            } else {
                                failCount++;
                                report.AppendLine("[불일치] " + fileName);
                            }
                        }
                    }
                }

                this.BeginInvoke((MethodInvoker)delegate {
                    StopAnimation(prgSplit, lblSplitProgress);
                    SetTaskRunningState(false, null);
                    txtLog.AppendText(report.ToString());
                    string summary = string.Format("검증 완료 — 일치: {0}개, 불일치: {1}개, 누락: {2}개", okCount, failCount, missingCount);
                    txtLog.AppendText(summary + "\r\n");
                    if (onDone != null) onDone(failCount == 0 && missingCount == 0, summary);
                });
            });
        }

        private void BtnUsbHelper_Click(object sender, EventArgs e)
        {
            string outDir = txtOut.Text;
            if (!Directory.Exists(outDir)) {
                MessageBox.Show("먼저 유효한 출력 폴더(예: USB의 sources 폴더)를 지정해 주세요.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            UsbTargetInfo targetInfo;
            string targetError;
            if (!TryGetUsbTargetInfo(outDir, out targetInfo, out targetError)) {
                MessageBox.Show(T("USB 대상 사전 점검을 통과하지 못했습니다:\n", "USB target preflight failed:\n") + targetError,
                    T("대상 확인 실패", "Target check failed"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Form helperForm = new Form {
                Text = T("USB 설치 보조 (ei.cfg / autounattend.xml / ISO 원스톱 제작)", "USB Install Helper"),
                Size = new Size(510, 420),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MinimumSize = new Size(480, 390),
                MaximizeBox = true,
                MinimizeBox = false
            };

            Label lblDesc = new Label {
                Location = new Point(15, 15),
                Size = new Size(465, 82),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Text = FormatUsbTargetSummary(targetInfo) + "\n" +
                    T("출력 경로: ", "Output path: ") + outDir +
                    T("\nNTFS는 일부 UEFI 펌웨어에서 부팅되지 않을 수 있습니다.", "\nNTFS may not boot on some UEFI firmware.")
            };

            Button btnEiCfg = new Button { Location = new Point(15, 108), Size = new Size(465, 32), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Text = "ei.cfg 생성 (모든 에디션 선택 화면 활성화)" };
            btnEiCfg.Click += (s2, e2) => {
                string eiPath = Path.Combine(outDir, "ei.cfg");
                UsbTargetInfo currentTarget;
                if (!ConfirmUsbTargetPreflight(outDir, 0, "ei.cfg", out currentTarget)) return;
                if (File.Exists(eiPath)) {
                    if (MessageBox.Show("ei.cfg가 이미 존재합니다. 덮어쓰시겠습니까?", "확인", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                }
                File.WriteAllText(eiPath, "[Channel]\r\nRetail\r\n[VL]\r\n0\r\n", Encoding.ASCII);
                txtLog.AppendText("ei.cfg 생성 완료: " + eiPath + "\r\n");
                MessageBox.Show("ei.cfg 생성이 완료되었습니다.\n경로: " + eiPath, "성공", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            Button btnAutounattend = new Button { Location = new Point(15, 148), Size = new Size(465, 32), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Text = "autounattend.xml 복사 (드라이브 루트에 배치)" };
            btnAutounattend.Click += (s2, e2) => {
                OpenFileDialog dlg = new OpenFileDialog { Filter = "XML 응답 파일 (*.xml)|*.xml|모든 파일 (*.*)|*.*" };
                if (dlg.ShowDialog() != DialogResult.OK) return;
                string sourceXml;
                try {
                    sourceXml = File.ReadAllText(dlg.FileName, Encoding.UTF8);
                } catch (Exception ex) {
                    MessageBox.Show(T("응답 파일을 읽을 수 없습니다: ", "Could not read the answer file: ") + ex.Message,
                        T("오류", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                if (!ConfirmLabConfigBypass(sourceXml, T("Windows 설치 USB 루트에 복사", "copy to the Windows installation USB root"))) return;
                string rootDir = Path.GetPathRoot(outDir);
                string dstPath = Path.Combine(rootDir, "autounattend.xml");
                UsbTargetInfo currentTarget;
                if (!ConfirmUsbTargetPreflight(rootDir, new FileInfo(dlg.FileName).Length, "autounattend.xml", out currentTarget)) return;
                if (File.Exists(dstPath)) {
                    if (MessageBox.Show("대상 루트에 autounattend.xml이 이미 존재합니다. 덮어쓰시겠습니까?", "확인", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                }
                File.Copy(dlg.FileName, dstPath, true);
                txtLog.AppendText("autounattend.xml 복사 완료: " + dstPath + "\r\n");
                MessageBox.Show("autounattend.xml 복사가 완료되었습니다.\n경로: " + dstPath, "성공", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            Button btnCopyIso = new Button {
                Location = new Point(15, 188),
                Size = new Size(465, 32),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Text = "마운트된 ISO 나머지 설치 파일 USB 일괄 복사",
                Enabled = !string.IsNullOrEmpty(mountedIsoDriveLetter)
            };
            btnCopyIso.Click += (s2, e2) => {
                string usbRoot = Path.GetPathRoot(outDir);
                string isoRoot = mountedIsoDriveLetter + ":\\";
                if (!Directory.Exists(isoRoot)) {
                    MessageBox.Show("마운트된 ISO 드라이브를 찾을 수 없습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                List<string> copyPlan;
                long requiredBytes;
                string planError;
                if (!TryBuildIsoCopyPlan(isoRoot, true, out copyPlan, out requiredBytes, out planError)) {
                    MessageBox.Show(T("ISO 사전 점검 실패:\n", "ISO preflight failed:\n") + planError,
                        T("복사 중단", "Copy stopped"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                UsbTargetInfo currentTarget;
                if (!ConfirmUsbTargetPreflight(usbRoot, requiredBytes, "ISO installation-file copy", out currentTarget, copyPlan, isoRoot)) return;
                if (!ConfirmExistingIsoCopyTargets(isoRoot, usbRoot, true)) return;
                if (MessageBox.Show(string.Format(T(
                    "{0}개의 파일을 {1}로 복사합니다. sources\\install.wim/esd는 제외합니다.\n필수 파일과 복사된 각 파일의 SHA-256을 확인합니다.\n계속하시겠습니까?",
                    "Copy {0} file(s) from the ISO to {1}. sources\\install.wim/esd are excluded.\nRequired files and SHA-256 of every copied file will be checked.\nContinue?"),
                    copyPlan.Count, usbRoot), T("ISO 파일 일괄 복사", "Copy ISO files"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                helperForm.Close();
                SetTaskRunningState(true, null);
                StartAnimation(prgSplit, lblSplitProgress, "ISO USB 복사");
                txtLog.AppendText(string.Format("ISO 일괄 복사 시작: {0} -> {1}\r\n", isoRoot, usbRoot));
                ThreadPool.QueueUserWorkItem(st => {
                    IsoCopyResult copyResult = CopyUsbIsoFilesAndVerify(isoRoot, usbRoot, true);
                    this.BeginInvoke((MethodInvoker)delegate {
                        StopAnimation(prgSplit, lblSplitProgress);
                        SetTaskRunningState(false, null);
                        txtLog.AppendText(copyResult.Summary + "\r\n");
                        if (!string.IsNullOrEmpty(copyResult.Error)) {
                            txtLog.AppendText("ISO 복사/검증 오류: " + copyResult.Error + "\r\n");
                            MessageBox.Show(T("ISO 파일 복사 또는 검증에 실패했습니다:\n", "ISO copy or verification failed:\n") +
                                copyResult.Error + "\n\n" + copyResult.Summary, T("오류", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                        } else {
                            txtLog.AppendText(T("ISO 설치 파일 복사 및 SHA-256 검증 완료.\r\n", "ISO installation files copied and SHA-256 verified.\r\n"));
                            MessageBox.Show(T("필수 설치 파일 확인과 복사 파일 SHA-256 검증을 통과했습니다.\n", "Required installation-file checks and copied-file SHA-256 verification passed.\n") +
                                copyResult.Summary, T("완료", "Done"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                    });
                });
            };

            Button btnOneStopUsb = new Button {
                Location = new Point(15, 228),
                Size = new Size(465, 34),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Text = "원스톱 부팅 USB 제작 (ISO 복사 + 자동 분할 + 검증)",
                BackColor = Color.LightSkyBlue,
                Enabled = !string.IsNullOrEmpty(mountedIsoDriveLetter)
            };
            btnOneStopUsb.Click += (s2, e2) => {
                string usbRoot = Path.GetPathRoot(outDir);
                string isoRoot = mountedIsoDriveLetter + ":\\";
                if (!Directory.Exists(isoRoot)) {
                    MessageBox.Show("마운트된 ISO 드라이브를 찾을 수 없습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                List<string> copyPlan;
                long requiredBytes;
                string planError;
                if (!TryBuildIsoCopyPlan(isoRoot, true, out copyPlan, out requiredBytes, out planError)) {
                    MessageBox.Show(T("ISO 사전 점검 실패:\n", "ISO preflight failed:\n") + planError,
                        T("원스톱 제작 중단", "One-stop creation stopped"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                UsbTargetInfo currentTarget;
                if (!ConfirmUsbTargetPreflight(usbRoot, requiredBytes, "one-stop boot USB copy", out currentTarget, copyPlan, isoRoot)) return;
                if (!ConfirmExistingIsoCopyTargets(isoRoot, usbRoot, true)) return;
                if (MessageBox.Show(string.Format(T(
                    "원스톱 부팅 USB 제작을 시작합니다.\n• ISO: {0}\n• 대상 USB: {1}\n• ISO 복사 파일: {2}개\n\n1) 필수 설치 파일 사전 확인\n2) ISO 파일 복사 및 파일별 SHA-256 확인\n3) install.wim/esd 분할 및 기존 자동 검증\n\n계속하시겠습니까?",
                    "Start one-stop boot USB creation.\n• ISO: {0}\n• USB target: {1}\n• ISO files to copy: {2}\n\n1) Precheck required installation files\n2) Copy ISO files and verify each SHA-256\n3) Split install.wim/esd and run existing automatic verification\n\nContinue?"),
                    isoRoot, usbRoot, copyPlan.Count),
                    "원스톱 부팅 USB 제작", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                helperForm.Close();
                RunOneStopBootUsb(isoRoot, usbRoot, outDir);
            };

            Button btnGenUnattend = new Button {
                Location = new Point(15, 270),
                Size = new Size(465, 34),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Text = T("간편 autounattend.xml 생성기 (한국어/OOBE/LabConfig 선택)", "Simple autounattend.xml Generator (optional LabConfig)"),
                BackColor = Color.LightGreen
            };
            btnGenUnattend.Click += (s2, e2) => {
                helperForm.Close();
                ShowAutounattendGenerator(outDir);
            };

            helperForm.Controls.Add(lblDesc);
            helperForm.Controls.Add(btnEiCfg);
            helperForm.Controls.Add(btnAutounattend);
            helperForm.Controls.Add(btnCopyIso);
            helperForm.Controls.Add(btnOneStopUsb);
            helperForm.Controls.Add(btnGenUnattend);
            helperForm.AutoScroll = true;
            ApplyThemeToForm(helperForm);
            helperForm.ShowDialog(this);
        }

        private void ShowAutounattendGenerator(string outDir)
        {
            ShowAutounattendWizard(outDir);
        }

        private void ShowAutounattendWizard(string outDir)
        {
            EnsureAnswerProfiles();
            Rectangle area = Screen.FromControl(this).WorkingArea;
            int width = Math.Min(920, Math.Max(760, area.Width - 40));
            int height = Math.Min(720, Math.Max(560, area.Height - 40));
            Form wizard = new Form {
                Text = T("autounattend.xml 설치 설정 마법사", "autounattend.xml Setup Wizard"),
                Size = new Size(width, height),
                MinimumSize = new Size(Math.Min(760, width), Math.Min(560, height)),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable,
                MaximizeBox = true,
                MinimizeBox = false
            };

            Label stepLabel = new Label { Dock = DockStyle.Top, Height = 34, TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font(Font.FontFamily, 10F, FontStyle.Bold), Padding = new Padding(12, 4, 12, 4) };
            TableLayoutPanel content = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 1,
                Padding = new Padding(12), AutoScroll = true
            };
            Panel[] pages = new Panel[5];
            for (int i = 0; i < pages.Length; i++) {
                pages[i] = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Visible = i == 0 };
            }

            ComboBox profile = new ComboBox { Location = new Point(20, 60), Size = new Size(240, 24), DropDownStyle = ComboBoxStyle.DropDownList };
            profile.Items.AddRange(new object[] { T("개인 설치", "Personal"), T("기업 배포", "Enterprise"), T("시험 설치", "Test") });
            profile.SelectedIndex = 0;
            Label profileNotice = new Label {
                Location = new Point(20, 96), Size = new Size(760, 72), ForeColor = Color.DarkOrange,
                Text = T("기업 배포는 기본적으로 로컬 계정을 만들지 않고, 개인/시험 유형은 초보자용 기본값을 제공합니다. 선택한 유형만 생성 XML에 반영됩니다.",
                    "Enterprise deployment does not create a local account by default; Personal and Test provide beginner defaults. Only the selected type is emitted.")
            };
            pages[0].Controls.Add(new Label { Location = new Point(20, 20), Size = new Size(650, 30), Font = new Font(Font.FontFamily, 12F, FontStyle.Bold),
                Text = T("1. 설치 유형을 선택하세요", "1. Choose installation type") });
            pages[0].Controls.Add(new Label { Location = new Point(20, 38), Size = new Size(180, 20), Text = T("프로필:", "Profile:") });
            pages[0].Controls.Add(profile); pages[0].Controls.Add(profileNotice);

            ComboBox locale = new ComboBox { Location = new Point(180, 20), Size = new Size(170, 24), DropDownStyle = ComboBoxStyle.DropDownList };
            locale.Items.AddRange(new object[] { "ko-KR", "en-US", "ja-JP", "fr-FR", "de-DE" });
            locale.SelectedIndex = 0;
            ComboBox targetVersion = new ComboBox { Location = new Point(180, 55), Size = new Size(170, 24), DropDownStyle = ComboBoxStyle.DropDownList };
            targetVersion.Items.AddRange(new object[] { "Windows 11", "Windows 10", T("기타/미확인", "Other/unknown") });
            targetVersion.SelectedIndex = 0;
            ComboBox architecture = new ComboBox { Location = new Point(180, 90), Size = new Size(170, 24), DropDownStyle = ComboBoxStyle.DropDownList };
            architecture.Items.AddRange(new object[] { "amd64", "x86", "arm64" });
            architecture.SelectedIndex = 0;
            CheckBox localAccount = new CheckBox { Location = new Point(20, 125), Size = new Size(330, 24),
                Text = T("오프라인 로컬 계정 만들기", "Create an offline local account"), Checked = true };
            TextBox userName = new TextBox { Location = new Point(180, 158), Size = new Size(170, 23), Text = "" };
            TextBox password = new TextBox { Location = new Point(180, 193), Size = new Size(170, 23), UseSystemPasswordChar = true, Text = "" };
            TextBox driverPath = new TextBox { Location = new Point(180, 228), Size = new Size(400, 23), Text = "" };
            CheckBox disableUpdates = new CheckBox { Location = new Point(20, 263), Size = new Size(520, 24),
                Text = T("Dynamic Update 비활성화 (업데이트 누락 위험)", "Disable Dynamic Update (may miss updates)") };
            Label secretWarning = new Label { Location = new Point(20, 300), Size = new Size(720, 44), ForeColor = Color.DarkOrange,
                Text = T("암호는 기본값으로 저장되지 않습니다. 입력하면 생성 XML에 평문으로 기록될 수 있습니다.",
                    "No password is stored by default. An entered password may be written as plaintext in the XML.") };
            pages[1].Controls.Add(new Label { Location = new Point(20, 20), Size = new Size(650, 30), Font = new Font(Font.FontFamily, 12F, FontStyle.Bold),
                Text = T("2. 기본 설치 설정", "2. Basic setup") });
            pages[1].Controls.Add(new Label { Location = new Point(20, 23), Size = new Size(150, 20), Text = T("언어/지역:", "Language/locale:") });
            pages[1].Controls.Add(locale);
            pages[1].Controls.Add(new Label { Location = new Point(20, 58), Size = new Size(150, 20), Text = T("Windows 대상:", "Windows target:") });
            pages[1].Controls.Add(targetVersion);
            pages[1].Controls.Add(new Label { Location = new Point(20, 93), Size = new Size(150, 20), Text = T("아키텍처:", "Architecture:") });
            pages[1].Controls.Add(architecture); pages[1].Controls.Add(localAccount);
            pages[1].Controls.Add(new Label { Location = new Point(20, 161), Size = new Size(150, 20), Text = T("사용자 이름:", "User name:") });
            pages[1].Controls.Add(userName);
            pages[1].Controls.Add(new Label { Location = new Point(20, 196), Size = new Size(150, 20), Text = T("암호:", "Password:") });
            pages[1].Controls.Add(password);
            pages[1].Controls.Add(new Label { Location = new Point(20, 231), Size = new Size(150, 20), Text = T("드라이버 경로:", "Driver path:") });
            pages[1].Controls.Add(driverPath); pages[1].Controls.Add(disableUpdates); pages[1].Controls.Add(secretWarning);

            ComboBox partition = new ComboBox { Location = new Point(20, 62), Size = new Size(220, 24), DropDownStyle = ComboBoxStyle.DropDownList };
            partition.Items.AddRange(new object[] { T("없음(권장)", "None (recommended)"), "UEFI / GPT", "BIOS / MBR" });
            partition.SelectedIndex = 0;
            NumericUpDown diskId = new NumericUpDown { Location = new Point(260, 62), Size = new Size(70, 24), Minimum = 0, Maximum = 255, Value = 0 };
            CheckBox wipeDisk = new CheckBox { Location = new Point(20, 100), Size = new Size(720, 50),
                Text = T("이 디스크 템플릿에 기존 파티션 삭제(WillWipeDisk=true)를 포함합니다.",
                    "Include destructive partition removal (WillWipeDisk=true) for this disk template."),
                Checked = false, Enabled = false };
            Label partitionWarning = new Label {
                Location = new Point(20, 155), Size = new Size(720, 150),
                ForeColor = Color.DarkRed, BorderStyle = BorderStyle.FixedSingle,
                Padding = new Padding(8), AutoSize = false,
                Text = T(
                    "• 없음(권장): 자동 파티션 설정을 넣지 않습니다. 설치 중 디스크를 직접 선택할 수 있어요.\n" +
                    "• 디스크 번호: 자동 설정을 선택했을 때 대상 디스크 번호입니다. 템플릿이 '없음'이면 사용되지 않습니다.\n" +
                    "• 기존 파티션 삭제: 선택한 디스크의 기존 파티션을 Windows 설치 과정에서 삭제하도록 XML에 기록합니다. XML 파일 생성만으로 즉시 삭제되지는 않지만, 나중에 이 파일로 설치하면 데이터가 지워질 수 있습니다.",
                    "• None (recommended): Does not add an automatic partition setup. You can select the disk directly during installation.\n" +
                    "• Disk number: The target disk number when an automatic setup is selected. It is not used when the template is 'None'.\n" +
                    "• Delete existing partitions: Records in the XML that Windows Setup should delete existing partitions on the selected disk. Creating the XML does not delete anything immediately, but installing with this file later may erase data.")
            };
            partition.SelectedIndexChanged += (s, e) => wipeDisk.Enabled = partition.SelectedIndex != 0;
            pages[2].Controls.Add(new Label { Location = new Point(20, 20), Size = new Size(650, 30), Font = new Font(Font.FontFamily, 12F, FontStyle.Bold),
                Text = T("3. 선택적 디스크 템플릿", "3. Optional disk template") });
            pages[2].Controls.Add(partition);
            pages[2].Controls.Add(new Label { Location = new Point(250, 40), Size = new Size(160, 20), Text = T("디스크 번호 / Disk number", "Disk number") });
            pages[2].Controls.Add(diskId); pages[2].Controls.Add(wipeDisk); pages[2].Controls.Add(partitionWarning);

            CheckBox bypassTpm = new CheckBox { Location = new Point(20, 80), Size = new Size(280, 24), Text = T("TPM 2.0 검사 우회", "Bypass TPM 2.0 check"), Checked = false };
            CheckBox bypassSecureBoot = new CheckBox { Location = new Point(20, 110), Size = new Size(280, 24), Text = T("Secure Boot 검사 우회", "Bypass Secure Boot check"), Checked = false };
            CheckBox bypassRam = new CheckBox { Location = new Point(20, 140), Size = new Size(280, 24), Text = T("RAM 검사 우회", "Bypass RAM check"), Checked = false };
            CheckBox bypassPreset = new CheckBox { Location = new Point(20, 170), Size = new Size(360, 24),
                Text = T("나열된 항목 모두 선택(미지원)", "Select all listed options (unsupported)"), Checked = false };
            Label bypassWarning = new Label { Location = new Point(20, 205), Size = new Size(720, 90), ForeColor = Color.DarkRed,
                Text = T("Microsoft 미지원: 호환성 문제, Microsoft 지원 및 업데이트(보안 업데이트 포함) 보장 없음. 기본 해제이며 요약에서 별도 확인합니다.",
                    "Unsupported by Microsoft: compatibility issues, no Microsoft support, and updates (including security updates) are not guaranteed. Default is off and requires confirmation in the summary.") };
            bypassPreset.CheckedChanged += (s, e) => {
                bypassTpm.Checked = bypassPreset.Checked;
                bypassSecureBoot.Checked = bypassPreset.Checked;
                bypassRam.Checked = bypassPreset.Checked;
            };
            pages[3].Controls.Add(new Label { Location = new Point(20, 20), Size = new Size(650, 30), Font = new Font(Font.FontFamily, 12F, FontStyle.Bold),
                Text = T("4. 선택형 Windows 11 하드웨어 검사 우회", "4. Optional Windows 11 hardware-check bypass") });
            pages[3].Controls.Add(bypassTpm); pages[3].Controls.Add(bypassSecureBoot); pages[3].Controls.Add(bypassRam);
            pages[3].Controls.Add(bypassPreset); pages[3].Controls.Add(bypassWarning);

            TextBox summary = new TextBox { Location = new Point(20, 58), Size = new Size(700, 280),
                Multiline = true, ScrollBars = ScrollBars.Both, ReadOnly = true, WordWrap = false,
                Font = new Font("Consolas", 9) };
            Label summaryStatus = new Label { Location = new Point(20, 348), Size = new Size(700, 70), ForeColor = Color.DarkOrange, Text = "" };
            Button openAdvanced = new Button { Location = new Point(20, 425), Size = new Size(220, 32),
                Text = T("고급 XML 편집 열기", "Open advanced XML editor") };
            pages[4].Controls.Add(new Label { Location = new Point(20, 20), Size = new Size(650, 30), Font = new Font(Font.FontFamily, 12F, FontStyle.Bold),
                Text = T("5. 요약, 검증 및 저장", "5. Summary, validation, and save") });
            pages[4].Controls.Add(summary); pages[4].Controls.Add(summaryStatus); pages[4].Controls.Add(openAdvanced);

            for (int i = 0; i < pages.Length; i++) content.Controls.Add(pages[i], 0, 0);

            Button back = new Button { Size = new Size(110, 34), Text = T("이전", "Previous"), Enabled = false };
            Button next = new Button { Size = new Size(110, 34), Text = T("다음", "Next"), BackColor = Color.LightSkyBlue };
            Button cancel = new Button { Size = new Size(110, 34), Text = T("취소", "Cancel"), DialogResult = DialogResult.Cancel };
            Button save = new Button { Size = new Size(150, 34), Text = T("XML 생성 및 저장", "Generate and save"), Enabled = false };
            FlowLayoutPanel nav = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false, Padding = new Padding(8) };
            nav.Controls.Add(cancel); nav.Controls.Add(next); nav.Controls.Add(save); nav.Controls.Add(back);

            int step = 0;
            Action updateProfileDefaults = () => {
                int index = profile.SelectedIndex;
                if (index == 0) { localAccount.Checked = true; userName.Text = "User"; disableUpdates.Checked = false; }
                else if (index == 1) { localAccount.Checked = false; userName.Text = ""; disableUpdates.Checked = false; }
                else { localAccount.Checked = true; userName.Text = "TestUser"; disableUpdates.Checked = false; }
            };
            profile.SelectedIndexChanged += (s, e) => updateProfileDefaults();

            Action updateStep = null;
            updateStep = () => {
                for (int i = 0; i < pages.Length; i++) pages[i].Visible = i == step;
                stepLabel.Text = string.Format(T("단계 {0}/5 — ", "Step {0}/5 — "),
                    step + 1) + new[] {
                    T("설치 유형", "Installation type"),
                    T("기본 설정", "Basic setup"),
                    T("디스크 템플릿", "Disk template"),
                    T("Windows 11 우회", "Windows 11 bypass"),
                    T("요약 및 검증", "Summary and validation")
                }[step];
                back.Enabled = step > 0;
                next.Enabled = step < pages.Length - 1;
                save.Enabled = step == pages.Length - 1;
                if (step == pages.Length - 1) {
                    if (partition.SelectedIndex == 0) wipeDisk.Checked = false;
                    string xml = BuildAutounattendWizardXml(
                        locale.Text, localAccount.Checked, userName.Text, password.Text, "", false,
                        partition.SelectedIndex, (int)diskId.Value, wipeDisk.Checked, driverPath.Text,
                        disableUpdates.Checked, architecture.Text,
                        bypassTpm.Checked, bypassRam.Checked, bypassSecureBoot.Checked);
                    summary.Text = xml;
                    try {
                        ValidateAutounattendXml(xml);
                        summaryStatus.Text = T("구조 검증 통과. 저장 전 파티션 삭제, LabConfig 및 평문 비밀값 확인을 다시 거칩니다.",
                            "Structural validation passed. Save will re-confirm partition removal, LabConfig, and plaintext secrets.");
                    } catch (XmlException ex) {
                        summaryStatus.Text = T("검증 오류: ", "Validation error: ") + ex.Message;
                    } catch (Exception ex) {
                        summaryStatus.Text = T("검증 오류: ", "Validation error: ") + ex.Message;
                    }
                }
            };

            back.Click += (s, e) => { if (step > 0) { step--; updateStep(); } };
            next.Click += (s, e) => {
                if (step == 1 && localAccount.Checked && string.IsNullOrWhiteSpace(userName.Text)) {
                    MessageBox.Show(T("로컬 계정 사용자 이름을 입력하거나 로컬 계정 생성을 해제하세요.",
                        "Enter a local-account user name or disable local-account creation."),
                        T("필수 설정", "Required setting"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (step == 1 && disableUpdates.Checked &&
                    MessageBox.Show(T("Dynamic Update를 비활성화하면 현재 업데이트를 받지 않을 수 있습니다. 계속하시겠습니까?",
                        "Disabling Dynamic Update may omit current updates. Continue?"),
                        T("업데이트 설정 확인", "Confirm update setting"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                if (step == 2 && wipeDisk.Checked &&
                    MessageBox.Show(string.Format(T("Disk {0}의 기존 파티션을 삭제하도록 XML에 {1} 템플릿을 포함합니다. 이 앱은 디스크를 변경하지 않지만 Windows Setup 실행 시 파티션이 삭제될 수 있습니다. 계속하시겠습니까?",
                        "The XML will include a {1} template that may instruct Windows Setup to delete existing partitions on Disk {0}. This app does not modify disks, but Setup may erase partitions. Continue?"),
                        diskId.Value, partition.SelectedItem),
                        T("파티션 삭제 위험 확인", "Confirm partition removal risk"),
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                if (step == 3) {
                    bool hasBypass = bypassTpm.Checked || bypassSecureBoot.Checked || bypassRam.Checked;
                    if (hasBypass && !ConfirmLabConfigBypass("BypassTPMCheck BypassSecureBootCheck BypassRAMCheck",
                        T("마법사에서 XML 생성", "generate XML in the wizard"))) return;
                }
                if (step < pages.Length - 1) { step++; updateStep(); }
            };
            save.Click += (s, e) => {
                if (string.IsNullOrWhiteSpace(summary.Text)) return;
                SaveAutounattendFromEditor(summary.Text, null);
            };
            openAdvanced.Click += (s, e) => {
                wizard.Hide();
                ShowAutounattendAdvancedEditor(outDir);
                wizard.Close();
            };
            cancel.Click += (s, e) => wizard.Close();
            wizard.FormClosing += (s, e) => { };

            updateProfileDefaults();
            updateStep();
            wizard.Controls.Add(content);
            wizard.Controls.Add(stepLabel);
            wizard.Controls.Add(nav);
            ApplyThemeToForm(wizard);
            wizard.ShowDialog(this);
        }

        private void ShowAutounattendAdvancedEditor(string outDir)
        {
            EnsureAnswerProfiles();
            Rectangle generatorWorkingArea = Screen.FromControl(this).WorkingArea;
            int generatorWidth = Math.Max(360, Math.Min(1320, generatorWorkingArea.Width - 40));
            int generatorHeight = Math.Max(360, Math.Min(930, generatorWorkingArea.Height - 40));
            Form genForm = new Form {
                Text = T("autounattend.xml 생성기 및 검증 편집기", "autounattend.xml Generator and Validator"),
                Size = new Size(generatorWidth, generatorHeight),
                StartPosition = FormStartPosition.CenterParent,
                MinimumSize = new Size(Math.Min(1100, generatorWidth), Math.Min(760, generatorHeight)),
                FormBorderStyle = FormBorderStyle.Sizable,
                MaximizeBox = true,
                MinimizeBox = false
            };
            Panel options = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            options.AutoScrollMinSize = new Size(1030, 375);
            Label passLegend = new Label {
                Location = new Point(12, 4), Size = new Size(1010, 22),
                Text = T("실행 패스: windowsPE = 설치/파티션/드라이버 · offlineServicing = 오프라인 업데이트 · specialize = 시스템 구성 · oobeSystem = 첫 사용자 설정",
                    "Setup passes: windowsPE = setup/partition/drivers · offlineServicing = offline updates · specialize = system configuration · oobeSystem = first-user setup")
            };
            options.Controls.Add(passLegend);

            Label profileLabel = new Label { Location = new Point(12, 31), Size = new Size(95, 22), Text = T("설정 프로필:", "Profile:") };
            ComboBox profiles = new ComboBox { Location = new Point(110, 29), Size = new Size(230, 24), DropDownStyle = ComboBoxStyle.DropDownList };
            Button loadProfile = new Button { Location = new Point(348, 28), Size = new Size(70, 27), Text = T("불러오기", "Load") };
            Button saveProfile = new Button { Location = new Point(422, 28), Size = new Size(75, 27), Text = T("저장", "Save") };
            Button duplicateProfile = new Button { Location = new Point(501, 28), Size = new Size(75, 27), Text = T("복제", "Duplicate") };
            Button deleteProfile = new Button { Location = new Point(580, 28), Size = new Size(75, 27), Text = T("삭제", "Delete") };
            options.Controls.Add(profileLabel); options.Controls.Add(profiles); options.Controls.Add(loadProfile);
            options.Controls.Add(saveProfile); options.Controls.Add(duplicateProfile); options.Controls.Add(deleteProfile);

            CheckBox cLocale = new CheckBox { Location = new Point(12, 60), Size = new Size(112, 22), Text = T("언어 설정:", "Locale:"), Checked = true };
            ComboBox locale = new ComboBox { Location = new Point(126, 59), Size = new Size(115, 24), DropDownStyle = ComboBoxStyle.DropDownList };
            locale.Items.AddRange(new object[] { "ko-KR", "en-US", "ja-JP", "fr-FR", "de-DE" });
            locale.SelectedIndex = 0;
            CheckBox cLocalAccount = new CheckBox { Location = new Point(250, 60), Size = new Size(260, 22), Text = T("OOBE 오프라인 로컬 계정", "OOBE offline local account"), Checked = true };
            Label userLabel = new Label { Location = new Point(512, 62), Size = new Size(55, 20), Text = T("사용자:", "User:") };
            TextBox tUser = new TextBox { Location = new Point(568, 59), Size = new Size(130, 23), Text = "User" };
            CheckBox cAutoLogon = new CheckBox { Location = new Point(705, 60), Size = new Size(200, 22), Text = T("첫 로그인 자동화", "Auto-logon once") };
            Label passwordLabel = new Label { Location = new Point(12, 88), Size = new Size(95, 20), Text = T("계정 암호:", "Account password:") };
            TextBox tPassword = new TextBox { Location = new Point(110, 85), Size = new Size(220, 23), UseSystemPasswordChar = true };
            Label keyLabel = new Label {
                Location = new Point(342, 84), Size = new Size(125, 28),
                AutoEllipsis = false, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
                Text = T("제품 키 (선택):", "Product key (optional):")
            };
            TextBox tProductKey = new TextBox { Location = new Point(470, 85), Size = new Size(165, 23), UseSystemPasswordChar = true };
            Label secretNotice = new Label {
                Location = new Point(645, 84), Size = new Size(350, 28),
                AutoEllipsis = false, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.DarkOrange,
                Text = T("Setup XML의 암호/키는 평문이 됩니다. 저장/USB 배포 전에 보호하고 설치 후 파일을 안전하게 폐기하세요.",
                    "Setup XML contains plaintext secrets. Protect it before saving/distribution and securely remove it after Setup.")
            };
            options.Controls.Add(cLocale); options.Controls.Add(locale); options.Controls.Add(cLocalAccount); options.Controls.Add(userLabel);
            options.Controls.Add(tUser); options.Controls.Add(cAutoLogon); options.Controls.Add(passwordLabel);
            options.Controls.Add(tPassword); options.Controls.Add(keyLabel); options.Controls.Add(tProductKey);
            options.Controls.Add(secretNotice);
            cLocalAccount.CheckedChanged += (s, e) => { tUser.Enabled = cLocalAccount.Checked; tPassword.Enabled = cLocalAccount.Checked; cAutoLogon.Enabled = cLocalAccount.Checked; };
            cAutoLogon.CheckedChanged += (s, e) => {
                if (cAutoLogon.Checked) cLocalAccount.Checked = true;
            };

            Label targetLabel = new Label { Location = new Point(12, 119), Size = new Size(105, 20), Text = T("Windows 대상:", "Windows target:") };
            ComboBox targetVersion = new ComboBox { Location = new Point(120, 116), Size = new Size(170, 24), DropDownStyle = ComboBoxStyle.DropDownList };
            targetVersion.Items.AddRange(new object[] { "Windows 11", "Windows 10", T("기타/미확인", "Other/unknown") });
            targetVersion.SelectedIndex = 0;
            Label archLabel = new Label { Location = new Point(300, 119), Size = new Size(70, 20), Text = T("아키텍처:", "Arch:") };
            ComboBox architecture = new ComboBox { Location = new Point(372, 116), Size = new Size(115, 24), DropDownStyle = ComboBoxStyle.DropDownList };
            architecture.Items.AddRange(new object[] { "amd64", "x86", "arm64" });
            architecture.SelectedIndex = 0;
            Label driverLabel = new Label { Location = new Point(500, 119), Size = new Size(95, 20), Text = T("드라이버 경로:", "Driver path:") };
            TextBox tDriverPath = new TextBox { Location = new Point(597, 116), Size = new Size(300, 23) };
            CheckBox cDisableUpdates = new CheckBox {
                Location = new Point(12, 148), Size = new Size(410, 22),
                Text = T("windowsPE: Dynamic Update 비활성화 (업데이트 제외 위험)", "windowsPE: Disable Dynamic Update (misses updates)")
            };
            Label compatibility = new Label {
                Location = new Point(430, 145), Size = new Size(565, 38), ForeColor = Color.DarkOrange,
                Text = T("호환성: Windows SIM(ADK)에서 대상 이미지/아키텍처별 검증이 필요합니다.", "Compatibility: validate against the target image/architecture in Windows SIM (ADK).")
            };
            options.Controls.Add(targetLabel); options.Controls.Add(targetVersion); options.Controls.Add(archLabel);
            options.Controls.Add(architecture); options.Controls.Add(driverLabel); options.Controls.Add(tDriverPath);
            options.Controls.Add(cDisableUpdates); options.Controls.Add(compatibility);

            Label partitionLabel = new Label { Location = new Point(12, 190), Size = new Size(125, 22), Text = T("파티션 템플릿:", "Partition template:") };
            ComboBox partitionMode = new ComboBox { Location = new Point(140, 187), Size = new Size(195, 24), DropDownStyle = ComboBoxStyle.DropDownList };
            partitionMode.Items.AddRange(new object[] { T("없음", "None"), "UEFI / GPT", "BIOS / MBR" });
            partitionMode.SelectedIndex = 0;
            Label diskLabel = new Label { Location = new Point(345, 190), Size = new Size(58, 20), Text = T("대상 Disk:", "Disk ID:") };
            NumericUpDown diskId = new NumericUpDown { Location = new Point(405, 187), Size = new Size(55, 24), Minimum = 0, Maximum = 255, Value = 0 };
            CheckBox cWipeDisk = new CheckBox {
                Location = new Point(470, 189), Size = new Size(525, 24),
                Text = T("DiskConfiguration에 WillWipeDisk=true 생성 (기존 디스크 파티션 삭제)", "Emit WillWipeDisk=true (deletes existing disk partitions)")
            };
            Label partitionWarning = new Label {
                Location = new Point(12, 216), Size = new Size(980, 35), ForeColor = Color.DarkRed,
                Text = T("파티션 설정은 기본 제외입니다. 포함하면 Windows Setup 실행 시 선택된 디스크를 지울 수 있습니다. 이 도구는 XML만 생성하고 파티션 작업은 실행하지 않습니다.",
                    "Partition instructions are excluded by default. If included, Windows Setup may erase the selected disk. This tool only generates XML; it does not partition disks.")
            };
            options.Controls.Add(partitionLabel); options.Controls.Add(partitionMode); options.Controls.Add(diskLabel); options.Controls.Add(diskId); options.Controls.Add(cWipeDisk); options.Controls.Add(partitionWarning);
            partitionMode.SelectedIndexChanged += (s, e) => cWipeDisk.Enabled = partitionMode.SelectedIndex != 0;
            cWipeDisk.Enabled = false;

            Label labConfigTitle = new Label { Location = new Point(12, 255), Size = new Size(300, 20), Text = T("선택형 LabConfig (windowsPE 전용)", "Optional LabConfig (windowsPE only)") };
            Label lblBypassWarning = new Label {
                Location = new Point(315, 251), Size = new Size(680, 32), ForeColor = Color.DarkOrange,
                Text = T("비공식·미지원이며 보안/업데이트 영향이 있습니다. 기본 해제 및 생성/저장 시 별도 재확인합니다.",
                    "Unofficial/unsupported; may affect security and updates. Defaults off; separately confirmed on generation/save.")
            };
            CheckBox cBypassTpm = new CheckBox { Location = new Point(12, 278), Size = new Size(230, 22), Text = T("TPM 2.0 우회", "Bypass TPM 2.0"), Checked = false };
            CheckBox cBypassSecureBoot = new CheckBox { Location = new Point(250, 278), Size = new Size(260, 22), Text = T("Secure Boot 우회", "Bypass Secure Boot"), Checked = false };
            CheckBox cBypassRam = new CheckBox { Location = new Point(520, 278), Size = new Size(220, 22), Text = T("RAM 우회", "Bypass RAM"), Checked = false };
            CheckBox cLabConfigPreset = new CheckBox {
                Location = new Point(12, 305), Size = new Size(280, 22),
                Text = T("현재 항목 모두 선택 (미지원)", "Select all listed options (unsupported)"),
                Checked = false
            };
            Label labConfigPreview = new Label {
                Location = new Point(300, 303), Size = new Size(695, 36), AutoEllipsis = true,
                ForeColor = Color.DarkSlateBlue,
                Text = T("미리보기 (windowsPE): 없음 (기본)", "Preview (windowsPE): None (default)")
            };
            options.Controls.Add(labConfigTitle); options.Controls.Add(lblBypassWarning);
            options.Controls.Add(cBypassTpm); options.Controls.Add(cBypassSecureBoot); options.Controls.Add(cBypassRam);
            options.Controls.Add(cLabConfigPreset); options.Controls.Add(labConfigPreview);

            string appAutounattendPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "autounattend.xml");
            string initialXml = File.Exists(appAutounattendPath) ? File.ReadAllText(appAutounattendPath, Encoding.UTF8) : "";
            TextBox txtXml = new TextBox {
                Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical, WordWrap = true,
                Font = new Font("Consolas", 9), Text = string.IsNullOrEmpty(initialXml) ? BuildAutounattendXml(
                    cLocale.Checked ? Convert.ToString(locale.SelectedItem, CultureInfo.InvariantCulture) : "", cLocalAccount.Checked, tUser.Text, tPassword.Text, tProductKey.Text,
                    cAutoLogon.Checked, partitionMode.SelectedIndex, (int)diskId.Value, cWipeDisk.Checked, tDriverPath.Text,
                    cDisableUpdates.Checked, architecture.Text, false, false, false) : initialXml
            };
            initialXml = txtXml.Text;
            Label passStatus = new Label {
                Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft,
                Text = T("패스 요약: XML을 분석하면 적용 패스를 표시합니다.", "Pass summary: validate XML to inspect its setup passes.")
            };
            options.Controls.Add(new Label { Location = new Point(12, 344), Size = new Size(400, 20), Text = T("검증 대상: Windows 10/11 선택은 안내용 메타데이터", "Target selector is advisory only") });

            targetVersion.SelectedIndexChanged += (s, e) => UpdateAutounattendCompatibility(targetVersion, architecture, locale, cBypassTpm, cBypassRam, cBypassSecureBoot, compatibility);
            architecture.SelectedIndexChanged += (s, e) => UpdateAutounattendCompatibility(targetVersion, architecture, locale, cBypassTpm, cBypassRam, cBypassSecureBoot, compatibility);
            locale.SelectedIndexChanged += (s, e) => UpdateAutounattendCompatibility(targetVersion, architecture, locale, cBypassTpm, cBypassRam, cBypassSecureBoot, compatibility);
            bool updatingLabConfigPreset = false;
            Action updateLabConfigPreview = () => {
                string preview = BuildLabConfigSelectionPreview(cBypassTpm.Checked, cBypassRam.Checked, cBypassSecureBoot.Checked);
                labConfigPreview.Text = T("미리보기 (windowsPE): ", "Preview (windowsPE): ") +
                    (string.IsNullOrEmpty(preview) ? T("없음 (기본)", "None (default)") : preview);
            };
            EventHandler bypassOptionChanged = (s, e) => {
                if (!updatingLabConfigPreset && cLabConfigPreset.Checked) {
                    updatingLabConfigPreset = true;
                    cLabConfigPreset.Checked = false;
                    updatingLabConfigPreset = false;
                }
                updateLabConfigPreview();
                UpdateAutounattendCompatibility(targetVersion, architecture, locale, cBypassTpm, cBypassRam, cBypassSecureBoot, compatibility);
            };
            cBypassTpm.CheckedChanged += bypassOptionChanged;
            cBypassRam.CheckedChanged += bypassOptionChanged;
            cBypassSecureBoot.CheckedChanged += bypassOptionChanged;
            cLabConfigPreset.CheckedChanged += (s, e) => {
                if (updatingLabConfigPreset) return;
                updatingLabConfigPreset = true;
                cBypassTpm.Checked = cLabConfigPreset.Checked;
                cBypassRam.Checked = cLabConfigPreset.Checked;
                cBypassSecureBoot.Checked = cLabConfigPreset.Checked;
                updatingLabConfigPreset = false;
                updateLabConfigPreview();
                UpdateAutounattendCompatibility(targetVersion, architecture, locale, cBypassTpm, cBypassRam, cBypassSecureBoot, compatibility);
            };
            updateLabConfigPreview();

            Button bGenerate = new Button { Text = T("미리보기 / 옵션에서 생성", "Preview / Generate from options"), Width = 185, Height = 30, Margin = new Padding(3) };
            Button bLoadXml = new Button { Text = T("XML 불러오기...", "Load XML..."), Width = 120, Height = 30, Margin = new Padding(3) };
            Button bValidate = new Button { Text = T("구조 검증", "Validate structure"), Width = 120, Height = 30, Margin = new Padding(3) };
            Button bCompare = new Button { Text = T("전/후 Diff 보기", "Compare before/after"), Width = 145, Height = 30, Margin = new Padding(3) };
            Button bSaveAs = new Button { Text = T("다른 이름으로 저장...", "Save As..."), Width = 145, Height = 30, Margin = new Padding(3) };
            Button bSaveApp = new Button { Text = T("앱 폴더에 저장", "Save in app folder"), Width = 135, Height = 30, Margin = new Padding(3) };
            Button bRestore = new Button { Text = T("백업에서 복원...", "Restore backup..."), Width = 145, Height = 30, Margin = new Padding(3) };
            FlowLayoutPanel buttons = new FlowLayoutPanel {
                Dock = DockStyle.Fill, Padding = new Padding(6), WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight, AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink
            };
            buttons.Controls.AddRange(new Control[] { bGenerate, bLoadXml, bValidate, bCompare, bSaveAs, bSaveApp, bRestore });

            Action refreshProfileList = () => {
                profiles.Items.Clear();
                foreach (AnswerProfile profile in localData.AnswerProfiles) profiles.Items.Add((profile.IsBuiltIn ? "[Built-in] " : "") + profile.Name);
                if (profiles.Items.Count > 0) profiles.SelectedIndex = 0;
            };
            refreshProfileList();
            Func<AnswerProfile> selectedProfile = () => profiles.SelectedIndex >= 0 && profiles.SelectedIndex < localData.AnswerProfiles.Count
                ? localData.AnswerProfiles[profiles.SelectedIndex] : null;
            Action<AnswerProfile> applyProfile = profile => {
                if (profile == null) return;
                string profileLocale = string.IsNullOrEmpty(profile.Locale) ? "ko-KR" : profile.Locale;
                int localeIndex = locale.Items.IndexOf(profileLocale);
                locale.SelectedIndex = localeIndex >= 0 ? localeIndex : 0;
                cLocale.Checked = !string.IsNullOrEmpty(profile.Locale);
                cLocalAccount.Checked = profile.CreateLocalAccount;
                tUser.Text = profile.UserName ?? "User";
                tPassword.Text = string.IsNullOrEmpty(profile.PasswordProtected) ? "" : UnprotectLocalPathContent(profile.PasswordProtected);
                tProductKey.Text = string.IsNullOrEmpty(profile.ProductKeyProtected) ? "" : UnprotectLocalPathContent(profile.ProductKeyProtected);
                cAutoLogon.Checked = profile.AutoLogon;
                partitionMode.SelectedIndex = Math.Max(0, Math.Min(partitionMode.Items.Count - 1, profile.PartitionMode));
                cWipeDisk.Checked = profile.WipeDisk;
                diskId.Value = Math.Max(diskId.Minimum, Math.Min(diskId.Maximum, profile.DiskId));
                tDriverPath.Text = profile.DriverPath ?? "";
                cDisableUpdates.Checked = profile.DisableDynamicUpdate;
                int targetIndex = targetVersion.Items.IndexOf(profile.TargetVersion ?? "Windows 11");
                if (targetIndex >= 0) targetVersion.SelectedIndex = targetIndex;
                int archIndex = architecture.Items.IndexOf(profile.Architecture ?? "amd64");
                if (archIndex >= 0) architecture.SelectedIndex = archIndex;
                cBypassTpm.Checked = profile.BypassTpm;
                cBypassRam.Checked = profile.BypassRam;
                cBypassSecureBoot.Checked = profile.BypassSecureBoot;
            };
            loadProfile.Click += (s, e) => { try { applyProfile(selectedProfile()); } catch (Exception ex) { MessageBox.Show(T("프로필 복호화 실패: ", "Could not decrypt profile: ") + ex.Message); } };
            Func<string, bool, AnswerProfile> readProfile = (name, builtIn) => new AnswerProfile {
                Name = name, Locale = cLocale.Checked ? Convert.ToString(locale.SelectedItem, CultureInfo.InvariantCulture) : "", CreateLocalAccount = cLocalAccount.Checked,
                UserName = tUser.Text.Trim(), PasswordProtected = string.IsNullOrEmpty(tPassword.Text) ? "" : ProtectLocalPathContent(tPassword.Text),
                ProductKeyProtected = string.IsNullOrEmpty(tProductKey.Text) ? "" : ProtectLocalPathContent(tProductKey.Text),
                AutoLogon = cAutoLogon.Checked, PartitionMode = partitionMode.SelectedIndex, WipeDisk = cWipeDisk.Checked, DiskId = (int)diskId.Value,
                DriverPath = tDriverPath.Text.Trim(), DisableDynamicUpdate = cDisableUpdates.Checked,
                TargetVersion = Convert.ToString(targetVersion.SelectedItem, CultureInfo.InvariantCulture),
                Architecture = Convert.ToString(architecture.SelectedItem, CultureInfo.InvariantCulture),
                BypassTpm = cBypassTpm.Checked, BypassRam = cBypassRam.Checked, BypassSecureBoot = cBypassSecureBoot.Checked,
                IsBuiltIn = builtIn
            };
            saveProfile.Click += (s, e) => {
                string name = PromptForProfileName(T("프로필 이름을 입력하세요.", "Enter a profile name."), T("응답 파일 프로필 저장", "Save answer-file profile"));
                if (string.IsNullOrWhiteSpace(name)) return;
                AnswerProfile existing = localData.AnswerProfiles.FirstOrDefault(p => string.Equals(p.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));
                if (existing != null && existing.IsBuiltIn) { MessageBox.Show(T("기본 제공 프로필은 덮어쓸 수 없습니다.", "Built-in profiles cannot be overwritten.")); return; }
                if (existing != null) localData.AnswerProfiles.Remove(existing);
                localData.AnswerProfiles.Add(readProfile(name.Trim(), false));
                SaveLocalData(); refreshProfileList();
            };
            duplicateProfile.Click += (s, e) => {
                AnswerProfile current = selectedProfile();
                if (current == null) return;
                string name = PromptForProfileName(current.Name + " copy", T("프로필 복제", "Duplicate profile"));
                if (string.IsNullOrWhiteSpace(name) || localData.AnswerProfiles.Any(p => string.Equals(p.Name, name.Trim(), StringComparison.OrdinalIgnoreCase))) return;
                AnswerProfile copy = readProfile(name.Trim(), false);
                if (current.IsBuiltIn) {
                    copy.Locale = current.Locale; copy.CreateLocalAccount = current.CreateLocalAccount;
                    copy.UserName = current.UserName; copy.PasswordProtected = current.PasswordProtected;
                    copy.ProductKeyProtected = current.ProductKeyProtected; copy.AutoLogon = current.AutoLogon;
                    copy.PartitionMode = current.PartitionMode; copy.WipeDisk = current.WipeDisk;
                    copy.DiskId = current.DiskId;
                    copy.DriverPath = current.DriverPath; copy.DisableDynamicUpdate = current.DisableDynamicUpdate;
                    copy.TargetVersion = current.TargetVersion; copy.Architecture = current.Architecture;
                    copy.BypassTpm = current.BypassTpm; copy.BypassRam = current.BypassRam; copy.BypassSecureBoot = current.BypassSecureBoot;
                }
                localData.AnswerProfiles.Add(copy); SaveLocalData(); refreshProfileList();
            };
            deleteProfile.Click += (s, e) => {
                AnswerProfile current = selectedProfile();
                if (current == null || current.IsBuiltIn) { MessageBox.Show(T("기본 제공 프로필은 삭제할 수 없습니다.", "Built-in profiles cannot be deleted.")); return; }
                if (MessageBox.Show(T("선택한 프로필을 삭제하시겠습니까?", "Delete selected profile?"), T("삭제 확인", "Confirm delete"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes) {
                    localData.AnswerProfiles.Remove(current); SaveLocalData(); refreshProfileList();
                }
            };

            bGenerate.Click += (s, e) => {
                bool hasBypass = cBypassTpm.Checked || cBypassRam.Checked || cBypassSecureBoot.Checked;
                if (cAutoLogon.Checked && string.IsNullOrEmpty(tPassword.Text)) {
                    MessageBox.Show(T("1회 자동 로그인을 사용하려면 계정 암호를 입력하세요.", "Enter an account password to enable one-time auto-logon."),
                        T("암호 필요", "Password required"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (cWipeDisk.Checked && partitionMode.SelectedIndex == 0) {
                    MessageBox.Show(T("파티션 템플릿을 선택해야 합니다.", "Choose a partition template first."), T("설정 오류", "Invalid settings"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return;
                }
                if (!string.IsNullOrWhiteSpace(tProductKey.Text) &&
                    !Regex.IsMatch(tProductKey.Text.Trim(), @"^[A-Za-z0-9]{5}(-[A-Za-z0-9]{5}){4}$")) {
                    MessageBox.Show(T("제품 키는 XXXXX-XXXXX-XXXXX-XXXXX-XXXXX 형식이어야 합니다.", "Product key must use the XXXXX-XXXXX-XXXXX-XXXXX-XXXXX format."),
                        T("제품 키 형식", "Invalid product key format"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return;
                }
                if ((!string.IsNullOrEmpty(tPassword.Text) || !string.IsNullOrEmpty(tProductKey.Text)) &&
                    MessageBox.Show(T("제품 키/암호는 생성 XML에 평문으로 기록됩니다. Setup은 이를 암호화하지 않습니다. 보안된 로컬 테스트/저장소에서만 사용하고 설치 미디어 공유 전 파일을 제거하세요.\n계속하시겠습니까?",
                        "Product keys/passwords are written in plaintext to the generated XML; Setup does not encrypt them. Use only in a secured local test/storage location and remove the file before sharing installation media.\nContinue?"),
                        T("평문 비밀값 확인", "Confirm plaintext secrets"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                if (cWipeDisk.Checked && MessageBox.Show(string.Format(T("생성되는 응답 파일은 Windows Setup에서 Disk {0}의 기존 파티션을 삭제하도록 설정합니다. Disk 번호는 설치 환경에 따라 달라질 수 있습니다. 이 앱은 디스크를 변경하지 않습니다.\n이 파괴적 설정을 XML에 포함하시겠습니까?",
                    "The answer file will instruct Windows Setup to delete existing partitions on Disk {0}. Disk numbering can differ in the Setup environment. This app will not modify disks.\nInclude this destructive setting in the XML?"), diskId.Value),
                    T("파티션 삭제 설정 확인", "Confirm destructive partition setting"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                string previous = txtXml.Text;
                if (HasLabConfigOptionConflict(previous, cBypassTpm.Checked, cBypassRam.Checked, cBypassSecureBoot.Checked) &&
                    MessageBox.Show(T("현재 XML의 LabConfig 키와 선택한 생성 옵션이 다릅니다. 생성하면 현재 편집 내용의 해당 키가 바뀌거나 제거됩니다.\n현재 XML을 선택한 옵션으로 교체하시겠습니까?",
                        "The LabConfig keys in the current XML differ from the selected generator options. Generating will change or remove those keys from the editor content.\nReplace the current XML with the selected options?"),
                        T("LabConfig 설정 충돌 확인", "Confirm LabConfig option conflict"),
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                if (hasBypass && !ConfirmLabConfigBypass("BypassTPMCheck BypassRAMCheck BypassSecureBootCheck",
                    T("옵션에서 XML 생성", "generate XML from options"))) return;
                txtXml.Text = BuildAutounattendXml(cLocale.Checked ? Convert.ToString(locale.SelectedItem, CultureInfo.InvariantCulture) : "", cLocalAccount.Checked, tUser.Text,
                    tPassword.Text, tProductKey.Text, cAutoLogon.Checked, partitionMode.SelectedIndex, (int)diskId.Value,
                    cWipeDisk.Checked, tDriverPath.Text, cDisableUpdates.Checked, architecture.Text,
                    cBypassTpm.Checked, cBypassRam.Checked, cBypassSecureBoot.Checked);
                ShowAutounattendDiff(initialXml, txtXml.Text);
                initialXml = previous;
                ValidateAutounattendAndShow(txtXml.Text, passStatus);
            };
            bLoadXml.Click += (s, e) => {
                OpenFileDialog dialog = new OpenFileDialog { Filter = "XML/backup (*.xml;*.bak*)|*.xml;*.bak*|All files (*.*)|*.*" };
                if (dialog.ShowDialog() != DialogResult.OK) return;
                try { initialXml = txtXml.Text; txtXml.Text = File.ReadAllText(dialog.FileName, Encoding.UTF8); ValidateAutounattendAndShow(txtXml.Text, passStatus); }
                catch (Exception ex) { MessageBox.Show(T("파일을 읽지 못했습니다: ", "Could not read the file: ") + ex.Message); }
            };
            bValidate.Click += (s, e) => ValidateAutounattendAndShow(txtXml.Text, passStatus);
            bCompare.Click += (s, e) => ShowAutounattendDiff(initialXml, txtXml.Text);
            bSaveAs.Click += (s, e) => SaveAutounattendFromEditor(txtXml.Text, null);
            bSaveApp.Click += (s, e) => SaveAutounattendFromEditor(txtXml.Text, appAutounattendPath);
            bRestore.Click += (s, e) => {
                OpenFileDialog dialog = new OpenFileDialog { Filter = "WimSplitter XML backups (*.bak.*)|*.bak.*|Backup files (*.bak*)|*.bak*" };
                if (dialog.ShowDialog() != DialogResult.OK) return;
                if (MessageBox.Show(T("선택한 백업을 앱 폴더의 autounattend.xml로 복원합니다. 현재 파일은 별도 백업됩니다. 계속하시겠습니까?",
                    "Restore the selected backup to the app-folder autounattend.xml. The current file will be backed up first. Continue?"),
                    T("백업 복원 확인", "Confirm restore"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                try {
                    string restored = File.ReadAllText(dialog.FileName, Encoding.UTF8);
                    ValidateAutounattendXml(restored);
                    if (HasAutounattendPlaintextSecrets(restored) &&
                        MessageBox.Show(T("이 백업에는 Setup에서 평문으로 읽히는 제품 키/암호가 있습니다. 복원 후 파일 접근을 제한하고 설치 후 안전하게 제거하세요.\n계속하시겠습니까?",
                            "This backup contains product keys/passwords that Setup reads as plaintext. Restrict access after restore and safely remove the file after Setup.\nContinue?"),
                            T("평문 비밀값 복원 확인", "Confirm restoring plaintext secrets"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                    if (!ConfirmAutounattendDiskWipe(restored, T("백업 복원", "restore backup"))) return;
                    if (!ConfirmLabConfigBypass(restored, T("백업 복원", "restore backup"))) return;
                    WriteAnswerFileWithBackup(appAutounattendPath, restored);
                    initialXml = txtXml.Text; txtXml.Text = restored;
                    MessageBox.Show(T("백업을 복원했습니다.", "Backup restored."));
                } catch (XmlSchemaException ex) {
                    MessageBox.Show(string.Format(T("백업 XML 검증을 중단했습니다. 행 {0}, 열 {1}: {2}", "Backup XML validation failed. Line {0}, column {1}: {2}"),
                        ex.LineNumber, ex.LinePosition, ex.Message), T("검증 실패", "Validation failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                } catch (Exception ex) { MessageBox.Show(T("백업을 복원하지 못했습니다: ", "Could not restore backup: ") + ex.Message); }
            };

            TableLayoutPanel editorLayout = new TableLayoutPanel {
                Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(6)
            };
            editorLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            editorLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 42F));
            editorLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 58F));
            editorLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            editorLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            editorLayout.Controls.Add(options, 0, 0);
            editorLayout.Controls.Add(txtXml, 0, 1);
            editorLayout.Controls.Add(passStatus, 0, 2);
            editorLayout.Controls.Add(buttons, 0, 3);
            genForm.Controls.Add(editorLayout);
            ApplyThemeToForm(genForm);
            UpdateAutounattendCompatibility(targetVersion, architecture, locale, cBypassTpm, cBypassRam, cBypassSecureBoot, compatibility);
            ValidateAutounattendAndShow(txtXml.Text, passStatus);
            genForm.ShowDialog(this);
        }

        private void EnsureAnswerProfiles()
        {
            if (localData.AnswerProfiles == null) localData.AnswerProfiles = new List<AnswerProfile>();
            string[] names = { "Enterprise", "Personal", "Test" };
            for (int i = 0; i < names.Length; i++) {
                if (localData.AnswerProfiles.Any(p => p.IsBuiltIn && string.Equals(p.Name, names[i], StringComparison.OrdinalIgnoreCase))) continue;
                localData.AnswerProfiles.Add(new AnswerProfile {
                    Name = names[i], IsBuiltIn = true, Locale = i == 0 ? "" : "ko-KR",
                    CreateLocalAccount = i != 0, UserName = "User",
                    PartitionMode = 0, WipeDisk = false, DiskId = 0, DisableDynamicUpdate = false,
                    TargetVersion = "Windows 11", Architecture = "amd64",
                    AutoLogon = false, BypassTpm = false, BypassRam = false, BypassSecureBoot = false
                });
            }
            SaveLocalData();
        }

        private static string BuildAutounattendWizardXml(string locale, bool createLocalAccount, string userName,
            string password, string productKey, bool autoLogon, int partitionMode, int targetDisk, bool wipeDisk,
            string driverPath, bool disableDynamicUpdate, string architecture,
            bool bypassTpm, bool bypassRam, bool bypassSecureBoot)
        {
            return BuildAutounattendXml(locale, createLocalAccount, userName, password, productKey, autoLogon,
                partitionMode, targetDisk, wipeDisk, driverPath, disableDynamicUpdate, architecture,
                bypassTpm, bypassRam, bypassSecureBoot);
        }

        private static string BuildAutounattendXml(string locale, bool createLocalAccount, string userName,
            string password, string productKey, bool autoLogon, int partitionMode, int targetDisk, bool wipeDisk,
            string driverPath, bool disableDynamicUpdate, string architecture, bool bypassTpm, bool bypassRam,
            bool bypassSecureBoot)
        {
            string arch = string.IsNullOrWhiteSpace(architecture) ? "amd64" : architecture;
            bool includeLocale = !string.IsNullOrWhiteSpace(locale);
            string language = includeLocale ? locale : "en-US";
            string inputLocale = GetAutounattendInputLocale(language);
            string escapedUser = System.Security.SecurityElement.Escape(string.IsNullOrWhiteSpace(userName) ? "User" : userName.Trim());
            StringBuilder xml = new StringBuilder();
            xml.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
            xml.AppendLine("<unattend xmlns=\"urn:schemas-microsoft-com:unattend\" xmlns:wcm=\"http://schemas.microsoft.com/WMIConfig/2002/State\">");
            bool includeLabConfig = bypassTpm || bypassRam || bypassSecureBoot;
            if (includeLocale || includeLabConfig || partitionMode != 0 || !string.IsNullOrWhiteSpace(productKey) ||
                !string.IsNullOrWhiteSpace(driverPath) || disableDynamicUpdate) {
                xml.AppendLine("  <settings pass=\"windowsPE\">");
                if (includeLocale) {
                    xml.AppendLine("    <component name=\"Microsoft-Windows-International-Core-WinPE\" processorArchitecture=\"" + arch + "\" publicKeyToken=\"31bf3856ad364e35\" language=\"neutral\" versionScope=\"nonSxS\"><SetupUILanguage><UILanguage>" + language + "</UILanguage></SetupUILanguage><InputLocale>" + inputLocale + "</InputLocale><SystemLocale>" + language + "</SystemLocale><UILanguage>" + language + "</UILanguage><UserLocale>" + language + "</UserLocale></component>");
                }
                if (partitionMode != 0 || !string.IsNullOrWhiteSpace(productKey) || disableDynamicUpdate || includeLabConfig) {
                    xml.AppendLine("    <component name=\"Microsoft-Windows-Setup\" processorArchitecture=\"" + arch + "\" publicKeyToken=\"31bf3856ad364e35\" language=\"neutral\" versionScope=\"nonSxS\">");
                    if (!string.IsNullOrWhiteSpace(productKey)) xml.AppendLine("      <UserData><AcceptEula>true</AcceptEula><ProductKey><Key>" + System.Security.SecurityElement.Escape(productKey.Trim()) + "</Key></ProductKey></UserData>");
                    if (disableDynamicUpdate) xml.AppendLine("      <DynamicUpdate><Enable>false</Enable></DynamicUpdate>");
                    if (partitionMode != 0 && wipeDisk) {
                        xml.AppendLine("      <ImageInstall><OSImage><InstallTo><DiskID>" + targetDisk.ToString(CultureInfo.InvariantCulture) + "</DiskID><PartitionID>" + (partitionMode == 1 ? "3" : "2") + "</PartitionID></InstallTo></OSImage></ImageInstall>");
                        xml.Append(BuildAutounattendPartitionXml(partitionMode, targetDisk));
                    }
                    if (includeLabConfig) {
                        xml.AppendLine("      <!-- Optional, unofficial LabConfig checks; not Microsoft-supported. -->");
                        xml.Append(BuildLabConfigRunSynchronousXml(bypassTpm, bypassRam, bypassSecureBoot));
                    }
                    xml.AppendLine("    </component>");
                }
                if (!string.IsNullOrWhiteSpace(driverPath)) {
                    xml.AppendLine("    <component name=\"Microsoft-Windows-PnpCustomizationsWinPE\" processorArchitecture=\"" + arch + "\" publicKeyToken=\"31bf3856ad364e35\" language=\"neutral\" versionScope=\"nonSxS\"><DriverPaths><PathAndCredentials wcm:action=\"add\"><Path>" + System.Security.SecurityElement.Escape(driverPath.Trim()) + "</Path></PathAndCredentials></DriverPaths></component>");
                }
                xml.AppendLine("  </settings>");
            }
            if (includeLocale || createLocalAccount || autoLogon) {
                xml.AppendLine("  <settings pass=\"oobeSystem\">");
                if (includeLocale) xml.AppendLine("    <component name=\"Microsoft-Windows-International-Core\" processorArchitecture=\"" + arch + "\" publicKeyToken=\"31bf3856ad364e35\" language=\"neutral\" versionScope=\"nonSxS\"><InputLocale>" + inputLocale + "</InputLocale><SystemLocale>" + language + "</SystemLocale><UILanguage>" + language + "</UILanguage><UserLocale>" + language + "</UserLocale></component>");
                xml.AppendLine("    <component name=\"Microsoft-Windows-Shell-Setup\" processorArchitecture=\"" + arch + "\" publicKeyToken=\"31bf3856ad364e35\" language=\"neutral\" versionScope=\"nonSxS\">");
                if (string.Equals(language, "ko-KR", StringComparison.OrdinalIgnoreCase)) xml.AppendLine("      <TimeZone>Korea Standard Time</TimeZone>");
                if (createLocalAccount) {
                    xml.AppendLine("      <OOBE><HideEULAPage>true</HideEULAPage><HideWirelessSetupInOOBE>true</HideWirelessSetupInOOBE><HideOnlineAccountScreens>true</HideOnlineAccountScreens><NetworkLocation>Work</NetworkLocation><ProtectYourPC>3</ProtectYourPC></OOBE>");
                    xml.AppendLine("      <UserAccounts><LocalAccounts><LocalAccount wcm:action=\"add\"><Name>" + escapedUser + "</Name><Group>Administrators</Group>" +
                        (string.IsNullOrEmpty(password) ? "" : "<Password><Value>" + System.Security.SecurityElement.Escape(password) + "</Value><PlainText>true</PlainText></Password>") +
                        "</LocalAccount></LocalAccounts></UserAccounts>");
                }
                if (autoLogon && createLocalAccount && !string.IsNullOrEmpty(password)) {
                    xml.AppendLine("      <AutoLogon><Username>" + escapedUser + "</Username><Enabled>true</Enabled><LogonCount>1</LogonCount><Password><Value>" +
                        System.Security.SecurityElement.Escape(password) + "</Value><PlainText>true</PlainText></Password></AutoLogon>");
                }
                xml.AppendLine("    </component>");
                xml.AppendLine("  </settings>");
            }
            xml.AppendLine("</unattend>");
            return xml.ToString();
        }

        private static string GetAutounattendInputLocale(string language)
        {
            switch ((language ?? "").ToLowerInvariant()) {
                case "ko-kr": return "0412:00000412";
                case "ja-jp": return "0411:00000411";
                case "fr-fr": return "040c:0000040c";
                case "de-de": return "0407:00000407";
                default: return "0409:00000409";
            }
        }

        private static string BuildAutounattendPartitionXml(int partitionMode, int targetDisk)
        {
            StringBuilder xml = new StringBuilder();
            xml.AppendLine("      <DiskConfiguration><Disk wcm:action=\"add\"><DiskID>" + targetDisk.ToString(CultureInfo.InvariantCulture) + "</DiskID><WillWipeDisk>true</WillWipeDisk><CreatePartitions>");
            if (partitionMode == 1) {
                xml.AppendLine("        <CreatePartition wcm:action=\"add\"><Order>1</Order><Type>EFI</Type><Size>100</Size></CreatePartition>");
                xml.AppendLine("        <CreatePartition wcm:action=\"add\"><Order>2</Order><Type>MSR</Type><Size>16</Size></CreatePartition>");
                xml.AppendLine("        <CreatePartition wcm:action=\"add\"><Order>3</Order><Type>Primary</Type><Extend>true</Extend></CreatePartition>");
                xml.AppendLine("      </CreatePartitions><ModifyPartitions><ModifyPartition wcm:action=\"add\"><Order>1</Order><PartitionID>1</PartitionID><Format>FAT32</Format><Label>System</Label></ModifyPartition><ModifyPartition wcm:action=\"add\"><Order>2</Order><PartitionID>3</PartitionID><Format>NTFS</Format><Label>Windows</Label></ModifyPartition></ModifyPartitions></Disk><WillShowUI>OnError</WillShowUI></DiskConfiguration>");
            } else {
                xml.AppendLine("        <CreatePartition wcm:action=\"add\"><Order>1</Order><Type>Primary</Type><Size>500</Size></CreatePartition>");
                xml.AppendLine("        <CreatePartition wcm:action=\"add\"><Order>2</Order><Type>Primary</Type><Extend>true</Extend></CreatePartition>");
                xml.AppendLine("      </CreatePartitions><ModifyPartitions><ModifyPartition wcm:action=\"add\"><Order>1</Order><PartitionID>1</PartitionID><Format>NTFS</Format><Label>System</Label><Active>true</Active></ModifyPartition><ModifyPartition wcm:action=\"add\"><Order>2</Order><PartitionID>2</PartitionID><Format>NTFS</Format><Label>Windows</Label></ModifyPartition></ModifyPartitions></Disk><WillShowUI>OnError</WillShowUI></DiskConfiguration>");
            }
            return xml.ToString();
        }

        private static string ValidateAutounattendXml(string xml)
        {
            const string unattendNamespace = "urn:schemas-microsoft-com:unattend";
            string xsdText =
                "<xs:schema xmlns:xs='http://www.w3.org/2001/XMLSchema' targetNamespace='" + unattendNamespace +
                "' xmlns:u='" + unattendNamespace + "' elementFormDefault='qualified'>" +
                "<xs:element name='unattend'><xs:complexType><xs:sequence>" +
                "<xs:element name='settings' minOccurs='0' maxOccurs='unbounded'><xs:complexType><xs:sequence>" +
                "<xs:any minOccurs='0' maxOccurs='unbounded' processContents='lax'/>" +
                "</xs:sequence><xs:attribute name='pass' type='xs:string' use='required'/></xs:complexType></xs:element>" +
                "</xs:sequence></xs:complexType></xs:element></xs:schema>";
            XmlSchemaSet schemas = new XmlSchemaSet();
            schemas.XmlResolver = null;
            using (StringReader schemaReader = new StringReader(xsdText)) {
                XmlSchema schema = XmlSchema.Read(schemaReader, delegate(object sender, ValidationEventArgs args) {
                    throw args.Exception;
                });
                schemas.Add(schema);
            }
            XmlReaderSettings settings = new XmlReaderSettings {
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                ValidationType = ValidationType.Schema,
                Schemas = schemas
            };
            settings.ValidationEventHandler += delegate(object sender, ValidationEventArgs args) {
                throw args.Exception;
            };
            using (StringReader textReader = new StringReader(xml ?? ""))
            using (XmlReader reader = XmlReader.Create(textReader, settings)) {
                while (reader.Read()) { }
            }

            XmlDocument document = new XmlDocument();
            document.XmlResolver = null;
            document.LoadXml(xml ?? "");
            if (document.DocumentElement == null || document.DocumentElement.LocalName != "unattend" ||
                document.DocumentElement.NamespaceURI != "urn:schemas-microsoft-com:unattend") {
                throw new XmlException("Root element must be {urn:schemas-microsoft-com:unattend}unattend.");
            }
            XmlNamespaceManager ns = new XmlNamespaceManager(document.NameTable);
            ns.AddNamespace("u", "urn:schemas-microsoft-com:unattend");
            foreach (XmlNode settingsNode in document.SelectNodes("/u:unattend/u:settings", ns)) {
                XmlAttribute pass = settingsNode.Attributes["pass"];
                string[] supportedPasses = { "windowsPE", "offlineServicing", "specialize", "oobeSystem" };
                if (pass == null || Array.IndexOf(supportedPasses, pass.Value) < 0)
                    throw new XmlException("Each settings element must declare a recognized execution pass.");
                HashSet<string> componentNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (XmlNode component in settingsNode.SelectNodes("u:component", ns)) {
                    XmlAttribute name = component.Attributes["name"];
                    XmlAttribute arch = component.Attributes["processorArchitecture"];
                    if (name == null || string.IsNullOrWhiteSpace(name.Value)) throw new XmlException("Every component requires a name attribute.");
                    if (arch == null || Array.IndexOf(new[] { "amd64", "x86", "arm64", "wow64", "neutral" }, arch.Value) < 0)
                        throw new XmlException("Every component requires a supported processorArchitecture value.");
                    if (!componentNames.Add(name.Value)) throw new XmlException("Duplicate component in pass: " + name.Value);
                }
            }
            if (GetLabConfigBypassKeys(xml).Length > 0 &&
                document.SelectNodes("/u:unattend/u:settings[@pass='windowsPE']", ns).Count == 0)
                throw new XmlException("LabConfig commands must be contained in the windowsPE pass.");
            return document.OuterXml;
        }

        private void ValidateAutounattendAndShow(string xml, Label status)
        {
            try {
                ValidateAutounattendXml(xml);
                XmlDocument document = new XmlDocument();
                document.XmlResolver = null;
                document.LoadXml(xml);
                XmlNamespaceManager ns = new XmlNamespaceManager(document.NameTable);
                ns.AddNamespace("u", "urn:schemas-microsoft-com:unattend");
                List<string> passes = new List<string>();
                foreach (XmlNode node in document.SelectNodes("/u:unattend/u:settings", ns)) passes.Add(node.Attributes["pass"].Value);
                status.Text = T("구조 검증 통과 · 패스: ", "Structural validation passed · passes: ") + string.Join(", ", passes.ToArray()) +
                    T(" · Windows SIM 전체 스키마 검증은 별도 수행", " · run full Windows SIM schema validation separately");
                MessageBox.Show(status.Text, T("XML 검증", "XML validation"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            } catch (XmlSchemaException ex) {
                status.Text = T("검증 오류: ", "Validation error: ") + ex.Message;
                MessageBox.Show(string.Format(T("autounattend XML 구조가 유효하지 않습니다.\n행: {0}, 열: {1}\n{2}",
                    "Invalid autounattend XML structure.\nLine: {0}, column: {1}\n{2}"), ex.LineNumber, ex.LinePosition, ex.Message),
                    T("XML 검증 실패", "XML validation failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            } catch (XmlException ex) {
                status.Text = T("검증 오류: ", "Validation error: ") + ex.Message;
                MessageBox.Show(string.Format(T("autounattend XML 구조가 유효하지 않습니다.\n행: {0}, 열: {1}\n{2}",
                    "Invalid autounattend XML structure.\nLine: {0}, column: {1}\n{2}"), ex.LineNumber, ex.LinePosition, ex.Message),
                    T("XML 검증 실패", "XML validation failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            } catch (Exception ex) {
                status.Text = T("검증 오류: ", "Validation error: ") + ex.Message;
                MessageBox.Show(status.Text, T("XML 검증 실패", "XML validation failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ShowAutounattendDiff(string before, string after)
        {
            Form diffForm = new Form { Text = T("autounattend.xml 전/후 미리보기 및 Diff", "autounattend.xml Before/After Preview and Diff"), Size = new Size(1050, 650), StartPosition = FormStartPosition.CenterParent };
            TabControl tabs = new TabControl { Dock = DockStyle.Fill };
            string[] names = { T("이전", "Before"), T("이후", "After"), "Diff" };
            string[] texts = { before ?? "", after ?? "", BuildTextDiff(before, after) };
            for (int i = 0; i < names.Length; i++) {
                TabPage page = new TabPage(names[i]);
                TextBox box = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, WordWrap = false, ScrollBars = ScrollBars.Both, Font = new Font("Consolas", 9), Text = texts[i] };
                page.Controls.Add(box); tabs.TabPages.Add(page);
            }
            diffForm.Controls.Add(tabs); ApplyThemeToForm(diffForm); diffForm.ShowDialog(this);
        }

        private static string BuildTextDiff(string before, string after)
        {
            string[] oldLines = (before ?? "").Replace("\r\n", "\n").Split('\n');
            string[] newLines = (after ?? "").Replace("\r\n", "\n").Split('\n');
            StringBuilder diff = new StringBuilder();
            diff.AppendLine("--- before"); diff.AppendLine("+++ after");
            int count = Math.Max(oldLines.Length, newLines.Length);
            for (int i = 0; i < count; i++) {
                string oldLine = i < oldLines.Length ? oldLines[i] : null;
                string newLine = i < newLines.Length ? newLines[i] : null;
                if (string.Equals(oldLine, newLine, StringComparison.Ordinal)) diff.AppendLine("  " + oldLine);
                else {
                    if (oldLine != null) diff.AppendLine("- " + oldLine);
                    if (newLine != null) diff.AppendLine("+ " + newLine);
                }
            }
            return diff.ToString();
        }

        private void SaveAutounattendFromEditor(string xml, string targetPath)
        {
            try {
                ValidateAutounattendXml(xml);
                if (HasAutounattendPlaintextSecrets(xml) &&
                    MessageBox.Show(T("이 XML에는 Setup에서 평문으로 읽히는 제품 키/암호가 있습니다. 파일 접근을 제한하고 설치 후 안전하게 제거할 책임이 사용자에게 있습니다.\n저장하시겠습니까?",
                        "This XML contains product keys/passwords that Setup reads as plaintext. You are responsible for restricting file access and safely removing it after Setup.\nSave anyway?"),
                        T("평문 비밀값 저장 확인", "Confirm saving plaintext secrets"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                if (!ConfirmAutounattendDiskWipe(xml, T("autounattend.xml 저장", "save answer file"))) return;
                if (!ConfirmLabConfigBypass(xml, T("autounattend.xml 저장", "save answer file"))) return;
                if (!string.IsNullOrEmpty(targetPath)) {
                    if (File.Exists(targetPath) && MessageBox.Show(T("기존 autounattend.xml을 백업하고 덮어쓰시겠습니까?", "Back up and overwrite the existing autounattend.xml?"),
                        T("덮어쓰기 확인", "Confirm overwrite"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                } else {
                    SaveFileDialog dialog = new SaveFileDialog { Filter = "XML (*.xml)|*.xml", FileName = "autounattend.xml" };
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    targetPath = dialog.FileName;
                    if (File.Exists(targetPath) && MessageBox.Show(T("기존 XML을 백업하고 덮어쓰시겠습니까?", "Back up and overwrite existing XML?"),
                        T("덮어쓰기 확인", "Confirm overwrite"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                }
                string backupPath = WriteAnswerFileWithBackup(targetPath, xml);
                txtLog.AppendText("autounattend.xml 저장 완료; 백업: " + (backupPath ?? T("새 파일", "new file")) + "\r\n");
                MessageBox.Show(T("저장되었습니다:\n", "Saved:\n") + targetPath +
                    (backupPath == null ? "" : T("\n백업: ", "\nBackup: ") + backupPath), T("완료", "Done"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            } catch (XmlSchemaException ex) {
                MessageBox.Show(string.Format(T("XML 저장을 중단했습니다. 행 {0}, 열 {1}: {2}", "XML save blocked. Line {0}, column {1}: {2}"),
                    ex.LineNumber, ex.LinePosition, ex.Message), T("검증 실패", "Validation failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            } catch (XmlException ex) {
                MessageBox.Show(string.Format(T("XML 저장을 중단했습니다. 행 {0}, 열 {1}: {2}", "XML save blocked. Line {0}, column {1}: {2}"),
                    ex.LineNumber, ex.LinePosition, ex.Message), T("검증 실패", "Validation failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            } catch (Exception ex) {
                MessageBox.Show(T("응답 파일을 저장하지 못했습니다: ", "Could not save answer file: ") + ex.Message, T("저장 실패", "Save failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static bool HasAutounattendPlaintextSecrets(string xml)
        {
            XmlDocument document = new XmlDocument();
            document.XmlResolver = null;
            document.LoadXml(xml ?? "");
            XmlNamespaceManager ns = new XmlNamespaceManager(document.NameTable);
            ns.AddNamespace("u", "urn:schemas-microsoft-com:unattend");
            XmlNodeList secrets = document.SelectNodes("//u:ProductKey/u:Key | //u:Password/u:Value", ns);
            foreach (XmlNode secret in secrets) {
                if (!string.IsNullOrWhiteSpace(secret.InnerText)) return true;
            }
            return false;
        }

        private bool ConfirmAutounattendDiskWipe(string xml, string action)
        {
            XmlDocument document = new XmlDocument();
            document.XmlResolver = null;
            document.LoadXml(xml ?? "");
            XmlNamespaceManager ns = new XmlNamespaceManager(document.NameTable);
            ns.AddNamespace("u", "urn:schemas-microsoft-com:unattend");
            XmlNodeList wipeNodes = document.SelectNodes("//u:WillWipeDisk", ns);
            foreach (XmlNode wipeNode in wipeNodes) {
                if (!string.Equals(wipeNode.InnerText.Trim(), "true", StringComparison.OrdinalIgnoreCase)) continue;
                return MessageBox.Show(T("이 응답 파일은 Windows Setup에서 대상 디스크의 기존 파티션을 삭제할 수 있는 WillWipeDisk 설정을 포함합니다.\n작업: ",
                    "This answer file contains WillWipeDisk, which can delete existing partitions on the target disk during Windows Setup.\nAction: ") + action +
                    T("\n계속하시겠습니까?", "\nContinue?"),
                    T("파티션 삭제 설정 확인", "Confirm destructive partition setting"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
            }
            return true;
        }

        private static string WriteAnswerFileWithBackup(string path, string xml)
        {
            string fullPath = Path.GetFullPath(path);
            string directory = Path.GetDirectoryName(fullPath);
            Directory.CreateDirectory(directory);
            string backup = null;
            if (File.Exists(fullPath)) {
                backup = fullPath + ".bak." + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);
                File.Copy(fullPath, backup, false);
            }
            string temp = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                File.WriteAllText(temp, xml, new UTF8Encoding(false));
                if (File.Exists(fullPath)) File.Replace(temp, fullPath, null);
                else File.Move(temp, fullPath);
            } finally {
                if (File.Exists(temp)) File.Delete(temp);
            }
            return backup;
        }

        private void UpdateAutounattendCompatibility(ComboBox target, ComboBox arch, ComboBox locale, CheckBox bypassTpm,
            CheckBox bypassRam, CheckBox bypassSecureBoot, Label warning)
        {
            string targetName = target.SelectedItem == null ? "unknown" : target.SelectedItem.ToString();
            string architecture = arch.SelectedItem == null ? "unknown" : arch.SelectedItem.ToString();
            string language = locale.SelectedItem == null ? "none" : locale.SelectedItem.ToString();
            bool bypass = bypassTpm.Checked || bypassRam.Checked || bypassSecureBoot.Checked;
            warning.Text = string.Format(T("대상 안내: {0}, {1}, 언어 {2}. 옵션 호환성은 이미지 빌드/ADK의 Windows SIM에서 검증하세요.{3}",
                "Target advisory: {0}, {1}, locale {2}. Validate option compatibility against the image/build using Windows SIM (ADK).{3}"),
                targetName, architecture, language,
                bypass ? T(" 선택한 LabConfig는 일반 설치 옵션이 아니며 미지원입니다.", " Selected LabConfig options are unofficial and unsupported.") : "");
        }

        private static string BuildLabConfigRunSynchronousXml(bool bypassTpm, bool bypassRam, bool bypassSecureBoot)
        {
            string[] selectedKeys = GetSelectedLabConfigBypassKeys(bypassTpm, bypassRam, bypassSecureBoot);
            if (selectedKeys.Length == 0) return "";
            StringBuilder xml = new StringBuilder();
            xml.AppendLine("      <RunSynchronous>");
            for (int i = 0; i < selectedKeys.Length; i++) {
                xml.AppendLine(string.Format(
                    "        <RunSynchronousCommand wcm:action=\"add\" xmlns:wcm=\"http://schemas.microsoft.com/WMIConfig/2002/State\"><Order>{0}</Order><Path>reg add HKLM\\SYSTEM\\Setup\\LabConfig /v {1} /t REG_DWORD /d 1 /f</Path></RunSynchronousCommand>",
                    i + 1, selectedKeys[i]));
            }
            xml.AppendLine("      </RunSynchronous>");
            return xml.ToString();
        }

        private static string[] GetSelectedLabConfigBypassKeys(bool bypassTpm, bool bypassRam, bool bypassSecureBoot)
        {
            List<string> selectedKeys = new List<string>();
            if (bypassTpm) selectedKeys.Add("BypassTPMCheck");
            if (bypassRam) selectedKeys.Add("BypassRAMCheck");
            if (bypassSecureBoot) selectedKeys.Add("BypassSecureBootCheck");
            return selectedKeys.ToArray();
        }

        private static string BuildLabConfigSelectionPreview(bool bypassTpm, bool bypassRam, bool bypassSecureBoot)
        {
            return string.Join(", ", GetSelectedLabConfigBypassKeys(bypassTpm, bypassRam, bypassSecureBoot));
        }

        private static string[] GetLabConfigBypassKeys(string xml)
        {
            string[] knownKeys = {
                "BypassTPMCheck", "BypassRAMCheck", "BypassSecureBootCheck",
                "BypassCPUCheck", "BypassStorageCheck"
            };
            List<string> found = new List<string>();
            if (string.IsNullOrEmpty(xml)) return found.ToArray();
            foreach (string key in knownKeys) {
                if (Regex.IsMatch(xml, @"\b" + Regex.Escape(key) + @"\b", RegexOptions.IgnoreCase)) found.Add(key);
            }
            return found.ToArray();
        }

        private static bool HasLabConfigOptionConflict(string xml, bool bypassTpm, bool bypassRam, bool bypassSecureBoot)
        {
            string[] existingKeys = GetLabConfigBypassKeys(xml);
            string[] selectedKeys = GetSelectedLabConfigBypassKeys(bypassTpm, bypassRam, bypassSecureBoot);
            if (existingKeys.Length != selectedKeys.Length) return true;
            foreach (string key in existingKeys) {
                if (!selectedKeys.Contains(key, StringComparer.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private bool ConfirmLabConfigBypass(string xml, string action)
        {
            string[] keys = GetLabConfigBypassKeys(xml);
            if (keys.Length == 0) return true;
            string[] unverifiedKeys = keys.Where(key =>
                string.Equals(key, "BypassCPUCheck", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(key, "BypassStorageCheck", StringComparison.OrdinalIgnoreCase)).ToArray();
            string message = string.Format(
                T("이 응답 파일에는 Microsoft가 지원하지 않는 Windows 11 LabConfig 하드웨어 검사 우회가 포함되어 있습니다.\n감지된 키: {0}\n작업: {1}\n\n호환성 문제가 발생할 수 있고 Microsoft 지원 및 업데이트(보안 업데이트 포함)가 보장되지 않습니다.{2}\n계속하시겠습니까?",
                    "This answer file contains Windows 11 LabConfig hardware-check bypasses that Microsoft does not support.\nDetected keys: {0}\nAction: {1}\n\nCompatibility issues may occur, and Microsoft support and updates (including security updates) are not guaranteed.{2}\nContinue?"),
                string.Join(", ", keys), action,
                unverifiedKeys.Length == 0 ? "" : T(
                    "\nCPU/저장소 키는 앱이 생성하지 않으며 현재 유효성이 확인되지 않았습니다: " + string.Join(", ", unverifiedKeys),
                    "\nCPU/storage keys are not generated by this app and their current effectiveness is unverified: " + string.Join(", ", unverifiedKeys)));
            return MessageBox.Show(message, T("지원되지 않는 옵션 확인", "Confirm unsupported options"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        private void RunOneStopBootUsb(string isoRoot, string usbRoot, string outDir)
        {
            SetTaskRunningState(true, null);
            StartAnimation(prgSplit, lblSplitProgress, "원스톱 USB 파일 복사");
            txtLog.AppendText("===========================================\r\n");
            txtLog.AppendText(string.Format("[원스톱 제작 1/2] ISO 부팅 파일 복사 중: {0} -> {1}\r\n", isoRoot, usbRoot));

            ThreadPool.QueueUserWorkItem(st => {
                IsoCopyResult copyResult = CopyUsbIsoFilesAndVerify(isoRoot, usbRoot, true);
                this.BeginInvoke((MethodInvoker)delegate {
                    StopAnimation(prgSplit, lblSplitProgress);
                    SetTaskRunningState(false, null);
                    txtLog.AppendText("[원스톱 제작 1/2] " + copyResult.Summary + "\r\n");
                    if (!string.IsNullOrEmpty(copyResult.Error)) {
                        txtLog.AppendText("ISO 복사/검증 오류: " + copyResult.Error + "\r\n");
                        MessageBox.Show(T("ISO 파일 복사 또는 SHA-256 검증에 실패했습니다:\n", "ISO copy or SHA-256 verification failed:\n") +
                            copyResult.Error + "\n\n" + copyResult.Summary, T("오류", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    txtLog.AppendText(T("[원스톱 제작 1/2] 필수 부팅 파일 확인 및 ISO 파일별 SHA-256 검증 완료. 자동 분할 단계로 이동합니다...\r\n",
                        "[One-stop 1/2] Required boot files and per-file ISO SHA-256 checks passed. Starting image split...\r\n"));
                    string wimSrc = Path.Combine(isoRoot, "sources\\install.wim");
                    string esdSrc = Path.Combine(isoRoot, "sources\\install.esd");
                    if (File.Exists(wimSrc)) {
                        txtFile.Text = wimSrc;
                        txtOut.Text = outDir;
                        chkGenChecksum.Checked = true;
                        chkAutoVerify.Checked = true;
                        StartSplit(this, EventArgs.Empty);
                    } else if (File.Exists(esdSrc)) {
                        txtLog.AppendText("[원스톱 제작] install.esd 감지됨 -> 임시 WIM 변환 후 자동 분할을 진행합니다...\r\n");
                        string tempDir = Path.Combine(Path.GetTempPath(), "WimSplitter_ESD_" + Guid.NewGuid().ToString("N").Substring(0, 6));
                        Directory.CreateDirectory(tempDir);
                        string tempWim = Path.Combine(tempDir, "install.wim");
                        string convArgs = string.Format("/Export-Image /SourceImageFile:\"{0}\" /SourceIndex:all /DestinationImageFile:\"{1}\" /Compress:max", esdSrc, tempWim);
                        RunDismAsync(convArgs, txtLog, prgSplit, lblSplitProgress, btnStopSplit, "ESD ➔ WIM 변환", elapsed => {
                            txtLog.AppendText("[원스톱 제작] 임시 WIM 변환 완료! 자동 분할을 시작합니다...\r\n");
                            txtFile.Text = tempWim;
                            txtOut.Text = outDir;
                            chkGenChecksum.Checked = true;
                            chkAutoVerify.Checked = true;
                            StartSplit(this, EventArgs.Empty);
                        });
                    } else {
                        MessageBox.Show("ISO 파일 복사는 완료되었으나 sources\\install.wim 또는 install.esd가 없습니다.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                });
            });
        }

        private void SaveLogToFile(TextBox logBox, string prefix)
        {
            SaveFileDialog dlg = new SaveFileDialog {
                Filter = "텍스트 파일 (*.txt)|*.txt|모든 파일 (*.*)|*.*",
                FileName = string.Format("WimSplitter_{0}_{1:yyyyMMdd_HHmmss}.txt", prefix, DateTime.Now)
            };
            if (dlg.ShowDialog() == DialogResult.OK) {
                File.WriteAllText(dlg.FileName, logBox.Text, Encoding.UTF8);
                MessageBox.Show("로그가 저장되었습니다.\n" + dlg.FileName, "저장 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private bool ConfirmDestinationPreflight(string operation, string sourcePath, string targetPath,
            bool requireNtfs, long requiredBytes, string selectedIndex, string partitionMode, bool singleFileOutput = true)
        {
            string fullTarget;
            string destinationDirectory;
            try {
                fullTarget = Path.GetFullPath(targetPath);
                destinationDirectory = Directory.Exists(fullTarget) ? fullTarget : Path.GetDirectoryName(fullTarget);
                if (string.IsNullOrEmpty(destinationDirectory) || !Directory.Exists(destinationDirectory)) {
                    MessageBox.Show(T("대상 폴더가 없거나 경로를 확인할 수 없습니다. 기존 폴더를 선택하세요.",
                        "The destination folder is missing or cannot be resolved. Choose an existing folder."),
                        T("대상 경로 확인 실패", "Destination path check failed"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            } catch (Exception ex) {
                MessageBox.Show(T("대상 경로를 확인할 수 없습니다: ", "Could not inspect destination path: ") + ex.Message,
                    T("사전 점검 실패", "Preflight failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            try {
                if (File.Exists(sourcePath) && !Directory.Exists(fullTarget) &&
                    string.Equals(Path.GetFullPath(sourcePath), fullTarget, StringComparison.OrdinalIgnoreCase)) {
                    MessageBox.Show(T("출력 경로가 원본 파일과 같습니다. 원본 손실을 막기 위해 작업을 중단했습니다.",
                        "The output path is the same as the source file. The operation was stopped to prevent source loss."),
                        T("원본/대상 충돌", "Source/target conflict"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
                if (Directory.Exists(sourcePath) && !Directory.Exists(fullTarget) &&
                    IsCaptureOutputInsideSource(sourcePath, fullTarget)) {
                    MessageBox.Show(T("출력 파일이 원본 폴더 안에 있습니다. 원본/대상 충돌을 막기 위해 작업을 중단했습니다.",
                        "The output file is inside the source folder. The operation was stopped to prevent a source/target collision."),
                        T("원본/대상 충돌", "Source/target conflict"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            } catch (Exception ex) {
                MessageBox.Show(T("원본과 대상 경로를 비교할 수 없습니다: ", "Could not compare source and destination paths: ") + ex.Message,
                    T("사전 점검 실패", "Preflight failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            string volume = Path.GetPathRoot(destinationDirectory);
            string fileSystem = T("확인 불가", "unavailable");
            string freeSpace = T("확인 불가", "unavailable");
            long freeSpaceBytes = -1;
            string volumeCheckError = null;
            try {
                DriveInfo drive = new DriveInfo(volume);
                if (!drive.IsReady) throw new IOException("The destination volume is not ready.");
                fileSystem = drive.DriveFormat;
                freeSpaceBytes = drive.AvailableFreeSpace;
                freeSpace = string.Format("{0:N2} GB", (double)freeSpaceBytes / (1024L * 1024L * 1024L));
                if (requireNtfs && !fileSystem.Equals("NTFS", StringComparison.OrdinalIgnoreCase)) {
                    MessageBox.Show(string.Format(T("이 작업의 대상은 NTFS여야 합니다.\n대상 볼륨: {0}\n파일시스템: {1}",
                        "This operation requires an NTFS destination.\nVolume: {0}\nFile system: {1}"), volume, fileSystem),
                        T("파일시스템이 지원되지 않음", "Unsupported file system"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            } catch (Exception ex) {
                volumeCheckError = ex.Message;
                if (requireNtfs) {
                    MessageBox.Show(T("대상 볼륨 파일시스템을 확인하지 못해 NTFS 여부를 검증할 수 없습니다. 안전을 위해 작업을 시작하지 않았습니다.\n",
                        "Could not verify the destination file system as NTFS. The operation was stopped for safety.\n") + volumeCheckError,
                        T("파일시스템 사전 점검 실패", "File-system preflight failed"),
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            }

            string required = requiredBytes > 0
                ? string.Format("{0:N2} GB", (double)requiredBytes / (1024L * 1024L * 1024L))
                : T("선택된 Index 기준으로 정확한 크기를 확인할 수 없음", "not determinable for the selected image Index");
            StringBuilder details = new StringBuilder();
            details.AppendLine(operation);
            if (!string.IsNullOrWhiteSpace(sourcePath)) details.AppendLine(T("원본: ", "Source: ") + sourcePath);
            details.AppendLine(T("대상: ", "Target: ") + fullTarget);
            details.AppendLine(string.Format(T("볼륨 / 파일시스템: {0} / {1}", "Volume / file system: {0} / {1}"), volume, fileSystem));
            details.AppendLine(string.Format(T("사용 가능 공간: {0} | 예상 필요: {1}", "Available space: {0} | Estimated required: {1}"), freeSpace, required));
            if (!string.IsNullOrWhiteSpace(volumeCheckError)) {
                details.AppendLine(T("볼륨 조회 오류: ", "Volume query error: ") + volumeCheckError);
            }
            if (requiredBytes > 0 && freeSpaceBytes >= 0 && freeSpaceBytes < requiredBytes) {
                details.AppendLine(T("경고: 사용 가능 공간이 예상 필요량보다 적습니다.", "Warning: available space is below the estimated requirement."));
            } else if (requiredBytes == 0) {
                details.AppendLine(T("주의: 선택 Index의 압축 해제 크기를 확인하지 않아 공간 필요량은 미확정입니다.", "Note: required space is unknown because the selected Index's expanded size was not measured."));
            }
            if (singleFileOutput && fileSystem.Equals("FAT32", StringComparison.OrdinalIgnoreCase) && !requireNtfs) {
                details.AppendLine(T("주의: FAT32는 단일 파일을 4 GiB보다 크게 저장할 수 없습니다.", "Note: FAT32 cannot store a single file larger than 4 GiB."));
                if (requiredBytes >= 4L * 1024L * 1024L * 1024L) {
                    details.AppendLine(T("원본 기준 추정 크기가 4 GiB 이상이며 압축 결과 크기는 달라질 수 있습니다.", "The source-based size estimate is at least 4 GiB; compression may change the final size."));
                }
            }
            if (!string.IsNullOrWhiteSpace(selectedIndex)) details.AppendLine(T("선택 Index: ", "Selected Index: ") + selectedIndex);
            if (!string.IsNullOrWhiteSpace(partitionMode)) details.AppendLine(T("펌웨어/파티션 모드: ", "Firmware/partition mode: ") + partitionMode);
            details.AppendLine(T("\n점검 정보와 대상이 맞는지 확인한 뒤 계속하시겠습니까?", "\nReview the preflight details and confirm the target before continuing?"));
            return MessageBox.Show(details.ToString(), T("작업 전 사전 점검", "Operation preflight"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        private void BtnSendTo_Click(object sender, EventArgs e)
        {
            string sendToDir = Environment.GetFolderPath(Environment.SpecialFolder.SendTo);
            string lnkPath = Path.Combine(sendToDir, "WimSplitter.lnk");
            if (File.Exists(lnkPath)) {
                if (MessageBox.Show("Windows '보내기(SendTo)' 메뉴에 이미 등록되어 있습니다.\n바로가기를 제거하시겠습니까?", "SendTo 해제", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) {
                    try {
                        File.Delete(lnkPath);
                        MessageBox.Show("'보내기(SendTo)' 바로가기가 제거되었습니다.", "완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    } catch (Exception ex) {
                        MessageBox.Show("제거 실패: " + ex.Message, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
                return;
            }
            try {
                string ps = string.Format("$s=(New-Object -COM WScript.Shell).CreateShortcut('{0}');$s.TargetPath='{1}';$s.Save()",
                    lnkPath.Replace("'", "''"), Application.ExecutablePath.Replace("'", "''"));
                ProcessStartInfo psi = new ProcessStartInfo {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"" + ps + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (Process p = Process.Start(psi)) { p.WaitForExit(); }
                MessageBox.Show("Windows '보내기(SendTo)' 메뉴에 등록되었습니다!\n탐색기에서 .wim/.esd/.swm/.iso 파일을 우클릭해 바로 실행할 수 있습니다.", "등록 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            } catch (Exception ex) {
                MessageBox.Show("SendTo 등록 중 오류: " + ex.Message, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnWimOptimize_Click(object sender, EventArgs e)
        {
            if (isTaskRunning) {
                MessageBox.Show("이미 다른 작업이 진행 중입니다.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string srcPath = txtConvSrc.Text;
            if (!File.Exists(srcPath)) {
                OpenFileDialog dlg = new OpenFileDialog { Filter = "WIM 파일 (*.wim)|*.wim|모든 파일 (*.*)|*.*" };
                if (dlg.ShowDialog() != DialogResult.OK) return;
                srcPath = dlg.FileName;
                txtConvSrc.Text = srcPath;
            }
            btnWimOptimize.Enabled = false;
            QueryWimImageIndexesAsync(srcPath, (images, loadError) => {
                string preview;
                try {
                    long sourceBytes = new FileInfo(srcPath).Length;
                    preview = BuildWimOptimizePreview(sourceBytes, images, loadError, currentLang == "en");
                } catch (Exception ex) {
                    preview = T(
                        "미리보기 정보를 표시하지 못했습니다. 실제 최적화는 기존 절차로 계속할 수 있습니다.\n오류: ",
                        "The preview could not be displayed. Optimization can continue using its existing workflow.\nError: ") + ex.Message;
                }
                DialogResult result = MessageBox.Show(this,
                    preview + "\n\n" + T("최적화를 계속하시겠습니까?", "Continue with optimization?"),
                    T("WIM 다이어트 실행 전 미리보기", "WIM Optimize Preview"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                btnWimOptimize.Enabled = !isTaskRunning;
                if (result != DialogResult.Yes || isTaskRunning) return;
                StartWimOptimize(srcPath);
            });
        }

        private void StartWimOptimize(string srcPath)
        {
            string dir = Path.GetDirectoryName(srcPath);
            string name = Path.GetFileNameWithoutExtension(srcPath);
            string optPath = Path.Combine(dir, name + "_optimized.wim");
            bool outputExists = File.Exists(optPath);
            if (outputExists) {
                if (MessageBox.Show("기존 최적화 파일이 존재합니다. 덮어쓰시겠습니까?\n" + optPath, "덮어쓰기 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            }
            long srcBytes = new FileInfo(srcPath).Length;
            if (!ConfirmDestinationPreflight(T("WIM 최적화 (all Index)", "Optimize WIM (all indexes)"),
                srcPath, optPath, false, srcBytes, "all",
                T("펌웨어/파티션 변경 없음", "No firmware/partition changes"))) return;
            FileInfo originalOutput = outputExists ? new FileInfo(optPath) : null;
            long originalOutputLength = originalOutput == null ? 0 : originalOutput.Length;
            DateTime originalOutputLastWriteUtc = originalOutput == null ? DateTime.MinValue : originalOutput.LastWriteTimeUtc;

            txtConvLog.AppendText("===========================================\r\n");
            txtConvLog.AppendText("WIM 다이어트(전체 인덱스 재압축 최적화) 시작...\r\n");
            txtConvLog.AppendText("원본: " + srcPath + "\r\n출력: " + optPath + "\r\n");
            btnWimOptimize.Enabled = false;
            QueryWimImageIndexesAsync(srcPath, (images, loadError) => {
                btnWimOptimize.Enabled = !isTaskRunning;
                if (!string.IsNullOrEmpty(loadError)) {
                    txtConvLog.AppendText("오류: 전체 이미지 인덱스를 조회하지 못했습니다. " + loadError + "\r\n");
                    MessageBox.Show(T("DISM에서 원본 이미지 인덱스를 조회하지 못해 최적화를 시작하지 않았습니다.\n", "Could not read the source image indexes, so optimization was not started.\n") + loadError,
                        T("이미지 인덱스 조회 실패", "Image index query failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                if (isTaskRunning) {
                    txtConvLog.AppendText("안내: 다른 작업이 시작되어 WIM 최적화를 취소했습니다.\r\n");
                    return;
                }

                List<string> commands;
                string tempOptPath = null;
                List<int> sourceIndexes = images.Select(image => image.Index).Distinct().OrderBy(index => index).ToList();
                try {
                    tempOptPath = CreateTemporaryImageOutputPath(optPath);
                    commands = BuildWimOptimizeExportArguments(srcPath, tempOptPath, sourceIndexes);
                } catch (Exception ex) {
                    txtConvLog.AppendText("오류: 최적화 명령을 준비하지 못했습니다. " + ex.Message + "\r\n");
                    MessageBox.Show(T("최적화 명령을 준비하지 못했습니다: ", "Could not prepare optimization commands: ") + ex.Message,
                        T("최적화 준비 실패", "Optimization preparation failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                if (BeginTrackedOperation("convert", srcPath, optPath, "all", "DISM") == null) return;

                for (int i = 0; i < sourceIndexes.Count; i++) {
                    txtConvLog.AppendText(string.Format(T("Index {0}/{1} 내보내기: 원본 Index {2}\r\n", "Exporting index {0}/{1}: source Index {2}\r\n"),
                        i + 1, sourceIndexes.Count, sourceIndexes[i]));
                }
                if (!string.IsNullOrEmpty(scratchDir) && Directory.Exists(scratchDir)) {
                    for (int i = 0; i < commands.Count; i++) {
                        if (commands[i].IndexOf("/ScratchDir", StringComparison.OrdinalIgnoreCase) < 0)
                            commands[i] += string.Format(" /ScratchDir:{0}", QuoteCommandLineArgument(scratchDir));
                    }
                }
                RunProcessSequenceAsync("dism.exe", commands, "DISM", txtConvLog, prgConv, lblConvProgress, btnStopConv, "WIM 최적화", elapsed => {
                    long outBytes = File.Exists(optPath) ? new FileInfo(optPath).Length : 0;
                    double srcMB = (double)srcBytes / (1024 * 1024);
                    double outMB = (double)outBytes / (1024 * 1024);
                    double saved = (srcBytes > 0) ? (1.0 - (double)outBytes / srcBytes) * 100.0 : 0;
                    string summary = string.Format("소요: {0} | {1:N1} MB ➔ {2:N1} MB ({3:0.0}% 절감)", FormatElapsed(elapsed), srcMB, outMB, saved);
                    txtConvLog.AppendText("성공: WIM 다이어트 완료! (" + summary + ")\r\n");
                    MessageBox.Show("WIM 다이어트 최적화가 완료되었습니다!\n" + summary + "\n생성 파일: " + optPath, "성공", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    HandleCompletionActions();
                }, () => DeleteTemporaryImageOutput(tempOptPath), null,
                () => CommitTemporaryImageOutput(tempOptPath, optPath, outputExists, originalOutputLength, originalOutputLastWriteUtc));
            });
        }

        private void BtnDismCleanup_Click(object sender, EventArgs e)
        {
            if (isTaskRunning) {
                MessageBox.Show("다른 작업이 진행 중일 때는 실행할 수 없습니다.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            btnDismCleanup.Enabled = false;
            ThreadPool.QueueUserWorkItem(st => {
                string infoOut = "";
                try {
                    ProcessStartInfo psi = new ProcessStartInfo {
                        FileName = "dism.exe",
                        Arguments = "/Get-MountedWimInfo",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        StandardOutputEncoding = Encoding.Default,
                        CreateNoWindow = true
                    };
                    using (Process p = Process.Start(psi)) {
                        infoOut = p.StandardOutput.ReadToEnd();
                        p.WaitForExit();
                    }
                } catch (Exception ex) {
                    infoOut = ex.Message;
                }
                this.BeginInvoke((MethodInvoker)delegate {
                    btnDismCleanup.Enabled = true;
                    Form cleanForm = new Form {
                        Text = "DISM 마운트 상태 조회 및 잔여물 정리",
                        Size = new Size(600, 420),
                        StartPosition = FormStartPosition.CenterParent
                    };
                    TextBox txtInfo = new TextBox {
                        Dock = DockStyle.Fill,
                        Multiline = true,
                        ReadOnly = true,
                        ScrollBars = ScrollBars.Both,
                        Font = new Font("굴림체", 9),
                        Text = infoOut
                    };
                    Panel bar = new Panel { Dock = DockStyle.Bottom, Height = 42 };
                    Button btnRunClean = new Button { Location = new Point(10, 7), Size = new Size(250, 28), Text = "손상된 마운트 정리 (/Cleanup-Wim)" };
                    btnRunClean.Click += (s2, e2) => {
                        btnRunClean.Enabled = false;
                        ThreadPool.QueueUserWorkItem(st2 => {
                            string cleanOut = "";
                            try {
                                ProcessStartInfo psi2 = new ProcessStartInfo {
                                    FileName = "dism.exe",
                                    Arguments = "/Cleanup-Wim",
                                    UseShellExecute = false,
                                    RedirectStandardOutput = true,
                                    StandardOutputEncoding = Encoding.Default,
                                    CreateNoWindow = true
                                };
                                using (Process p2 = Process.Start(psi2)) {
                                    cleanOut = p2.StandardOutput.ReadToEnd();
                                    p2.WaitForExit();
                                }
                            } catch (Exception ex2) {
                                cleanOut = ex2.Message;
                            }
                            this.BeginInvoke((MethodInvoker)delegate {
                                btnRunClean.Enabled = true;
                                txtInfo.Text = cleanOut;
                            });
                        });
                    };
                    bar.Controls.Add(btnRunClean);
                    cleanForm.Controls.Add(txtInfo);
                    cleanForm.Controls.Add(bar);
                    ApplyThemeToForm(cleanForm);
                    cleanForm.ShowDialog(this);
                });
            });
        }

        private void HandleCompletionActions()
        {
            if (autoDismountIso && !string.IsNullOrEmpty(mountedIsoPath)) {
                DismountIso(mountedIsoPath);
                mountedIsoPath = null;
                mountedIsoDriveLetter = null;
                txtLog.AppendText("안내: 마운트된 ISO가 자동 해제되었습니다.\r\n");
            }
            if (autoCleanTemp) {
                CleanupTempDirs();
            }
            if (trayIcon != null && trayIcon.Visible) {
                trayIcon.ShowBalloonTip(4000, "AhBi_WimToolkit", T("작업이 성공적으로 완료되었습니다!", "Task completed successfully!"), ToolTipIcon.Info);
            }
            if (chkBeepOnDone != null && chkBeepOnDone.Checked) {
                try { SystemSounds.Exclamation.Play(); } catch { }
            }
            if (!isWinPe && chkShutdownOnDone != null && chkShutdownOnDone.Checked) {
                try {
                    Process.Start("shutdown.exe", "/s /t 30 /c \"WimSplitter 작업 완료로 30초 후 PC를 종료합니다.\"");
                    DialogResult cancelRes = MessageBox.Show("작업이 완료되어 30초 후 PC가 자동 종료됩니다.\n종료를 취소하시겠습니까?", "자동 종료 안내", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                    if (cancelRes == DialogResult.Yes) {
                        Process.Start("shutdown.exe", "/a");
                    }
                } catch { }
            }
        }

        private void BtnExportBat_Click(object sender, EventArgs e)
        {
            int tabIdx = tabControl.SelectedIndex;
            string convertIndex = null;
            if (tabIdx == 2 && !TryGetConvertIndex(out convertIndex)) {
                MessageBox.Show(T("먼저 원본 이미지의 Index를 조회하고 사용할 항목을 선택하세요.", "Load the source image indexes and select an entry first."),
                    T("Index 선택 필요", "Index selection required"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("chcp 65001 >nul");
            sb.AppendLine("echo ===========================================");
            sb.AppendLine("echo  AhBi_WimToolkit v" + GetAppVersionString() + " Generated DISM Script");
            sb.AppendLine("echo ===========================================");
            sb.AppendLine("");

            if (tabIdx == 0) {
                string wimPath = txtFile.Text;
                string outDir = txtOut.Text;
                int sizeMB = GetSelectedSizeMB();
                string swmPath = Path.Combine(outDir, Path.GetFileNameWithoutExtension(wimPath) + ".swm");
                sb.AppendLine("REM [Split WIM]");
                sb.AppendLine(string.Format("dism.exe /Split-Image /ImageFile:\"{0}\" /SWMFile:\"{1}\" /FileSize:{2}", wimPath, swmPath, sizeMB));
            } else if (tabIdx == 1) {
                string swmPath = txtMergeSwm.Text;
                string outWim = txtMergeOutWim.Text;
                string dir = string.IsNullOrEmpty(swmPath) ? "" : Path.GetDirectoryName(swmPath);
                string baseName = string.IsNullOrEmpty(swmPath) ? "install" : Path.GetFileNameWithoutExtension(swmPath);
                if (baseName.EndsWith("1", StringComparison.OrdinalIgnoreCase)) baseName = baseName.Substring(0, baseName.Length - 1);
                string pattern = Path.Combine(dir, baseName + "*.swm");
                sb.AppendLine("REM [Merge SWM -> WIM]");
                sb.AppendLine(string.Format("dism.exe /Export-Image /SourceImageFile:\"{0}\" /SWMFile:\"{1}\" /SourceIndex:all /DestinationImageFile:\"{2}\"", swmPath, pattern, outWim));
            } else if (tabIdx == 2) {
                string src = txtConvSrc.Text;
                string dst = txtConvOut.Text;
                string comp = (cmbConvMode.SelectedIndex == 0) ? "/Compress:recovery" : "/Compress:max";
                sb.AppendLine("REM [Convert / Extract]");
                sb.AppendLine(string.Format("dism.exe /Export-Image /SourceImageFile:\"{0}\" /SourceIndex:{1} /DestinationImageFile:\"{2}\" {3}", src, convertIndex, dst, comp));
            } else {
                string capDir = txtCapSrc.Text;
                string outWim = txtCapOut.Text;
                string comp = (cmbCapCompress.SelectedIndex == 0) ? "max" : (cmbCapCompress.SelectedIndex == 1 ? "fast" : "none");
                string metadataArguments;
                try {
                    metadataArguments = BuildDismCaptureBatchMetadataArguments(txtCapName.Text, txtCapDescription.Text);
                } catch (ArgumentException ex) {
                    MessageBox.Show(T("배치 스크립트에 메타데이터를 안전하게 포함할 수 없습니다: ",
                        "Metadata cannot be safely embedded in a batch script: ") + ex.Message,
                        T("메타데이터 확인", "Check image metadata"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                sb.AppendLine("REM [Capture Folder -> WIM]");
                sb.AppendLine(string.Format("dism.exe /Capture-Image /ImageFile:\"{0}\" /CaptureDir:\"{1}\"{2} /Compress:{3}",
                    outWim, capDir, metadataArguments, comp));
            }
            sb.AppendLine("pause");

            SaveFileDialog dlg = new SaveFileDialog {
                Filter = "배치 파일 (*.bat)|*.bat|모든 파일 (*.*)|*.*",
                FileName = "WimSplitter_Task.bat"
            };
            if (dlg.ShowDialog() == DialogResult.OK) {
                File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(false));
                MessageBox.Show("DISM 배치 스크립트가 저장되었습니다.\n" + dlg.FileName, "내보내기 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private static string GetDefaultWimScriptContent()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("[ExclusionList]");
            sb.AppendLine("\\$ntfs.log");
            sb.AppendLine("\\hiberfil.sys");
            sb.AppendLine("\\pagefile.sys");
            sb.AppendLine("\\swapfile.sys");
            sb.AppendLine("\\System Volume Information");
            sb.AppendLine("\\$Recycle.Bin");
            sb.AppendLine("\\Windows\\CSC");
            return sb.ToString();
        }

        private string EnsureWimScriptFile(string targetDir)
        {
            string iniPath = Path.Combine(targetDir, "wimscript.ini");
            string customPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wimscript_custom.ini");
            string content = File.Exists(customPath) ? File.ReadAllText(customPath, Encoding.UTF8) : GetDefaultWimScriptContent();
            File.WriteAllText(iniPath, content, new UTF8Encoding(false));
            return iniPath;
        }

        private void BtnEditWimScript_Click(object sender, EventArgs e)
        {
            string customPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wimscript_custom.ini");
            Form wsForm = new Form {
                Text = T("wimscript.ini 사용자 정의 제외 목록 편집기", "wimscript.ini Custom Exclusion Editor"),
                Size = new Size(480, 350),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false
            };

            TextBox txtWs = new TextBox {
                Location = new Point(15, 15),
                Size = new Size(435, 235),
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font("Consolas", 9),
                Text = File.Exists(customPath) ? File.ReadAllText(customPath, Encoding.UTF8) : GetDefaultWimScriptContent()
            };

            Button bDef = new Button { Location = new Point(15, 262), Size = new Size(140, 34), Text = T("기본값 복원", "Restore Default") };
            bDef.Click += (s2, e2) => txtWs.Text = GetDefaultWimScriptContent();

            Button bSaveWs = new Button { Location = new Point(250, 262), Size = new Size(200, 34), Text = T("제외 목록 저장", "Save Exclusions"), BackColor = Color.LightSkyBlue };
            bSaveWs.Click += (s2, e2) => {
                File.WriteAllText(customPath, txtWs.Text, new UTF8Encoding(false));
                wsForm.Close();
                MessageBox.Show(T("사용자 정의 제외 목록이 저장되었습니다.\n", "Custom exclusions saved.\n") + customPath, T("저장 완료", "Saved"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            wsForm.Controls.Add(txtWs); wsForm.Controls.Add(bDef); wsForm.Controls.Add(bSaveWs);
            ApplyThemeToForm(wsForm);
            wsForm.ShowDialog(this);
        }

        private static string ResolveWimlibExecutablePath(string applicationBaseDirectory, bool is64BitProcess)
        {
            if (string.IsNullOrEmpty(applicationBaseDirectory)) throw new ArgumentException("Application base directory is required.", "applicationBaseDirectory");
            string architecture = is64BitProcess ? "x64" : "x86";
            return Path.Combine(applicationBaseDirectory, "wimlib", architecture, "wimlib-imagex.exe");
        }

        private string GetWimlibExecutablePath()
        {
            return ResolveWimlibExecutablePath(AppDomain.CurrentDomain.BaseDirectory, IntPtr.Size == 8);
        }

        private static bool DetectWindowsPe()
        {
            try {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Control\MiniNT", false)) {
                    if (key != null) return true;
                }
            } catch { }
            return false;
        }

        private static string GetNativeArchitectureName()
        {
            try {
                NativeSystemInfo info;
                GetNativeSystemInfo(out info);
                switch (info.ProcessorArchitecture) {
                    case 0: return "x86";
                    case 5: return "ARM";
                    case 6: return "Itanium";
                    case 9: return "x64";
                    case 12: return "ARM64";
                    default: return "unknown (" + info.ProcessorArchitecture.ToString(CultureInfo.InvariantCulture) + ")";
                }
            } catch {
                return IntPtr.Size == 8 ? "x64 (process fallback)" : "x86 (process fallback)";
            }
        }

        private static bool IsCurrentUserAdministrator()
        {
            try {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent()) {
                    return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
                }
            } catch {
                return false;
            }
        }

        private static bool IsDirectoryWritable(string path, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) {
                error = "Directory does not exist.";
                return false;
            }
            string probePath = Path.Combine(path, ".WimSplitter-write-check-" + Guid.NewGuid().ToString("N") + ".tmp");
            try {
                using (FileStream stream = new FileStream(probePath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                    stream.WriteByte(0);
                    stream.Flush();
                }
                File.Delete(probePath);
                return true;
            } catch (Exception ex) {
                error = ex.Message;
                try { if (File.Exists(probePath)) File.Delete(probePath); } catch { }
                return false;
            }
        }

        private string BuildWinPeDiagnosticsReport()
        {
            StringBuilder report = new StringBuilder();
            report.AppendLine("AhBi_WimToolkit v" + GetAppVersionString());
            report.AppendLine("Windows PE detected: " + (isWinPe ? "yes (MiniNT registry marker)" : "no"));
            report.AppendLine("Native architecture: " + nativeArchitecture + " · process: " + (IntPtr.Size == 8 ? "x64" : "x86"));
            report.AppendLine(".NET Framework / WinPE-NetFx: CLR " + Environment.Version +
                " · WinForms is running; framework component version is not independently queried");
            report.AppendLine("Administrator: " + (IsCurrentUserAdministrator() ? "yes" : "no"));
            string dismPath = Path.Combine(Environment.SystemDirectory, "dism.exe");
            report.AppendLine("DISM executable: " + (File.Exists(dismPath) ? dismPath : "missing"));
            string powershellPath = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell\\v1.0\\powershell.exe");
            report.AppendLine("Windows PowerShell: " + (File.Exists(powershellPath) ? powershellPath : "missing"));
            if (isArm64) {
                report.AppendLine("wimlib capture: unsupported on ARM64 (no ARM64 payload); DISM must be selected explicitly.");
            } else {
                string engine = GetWimlibExecutablePath();
                List<string> missing = GetMissingWimlibRuntimeFiles(AppDomain.CurrentDomain.BaseDirectory, IntPtr.Size == 8);
                report.AppendLine("wimlib process-matching engine: " + engine);
                report.AppendLine("wimlib runtime: " + (missing.Count == 0 ? "EXE and adjacent DLL present" : "MISSING: " + string.Join("; ", missing.ToArray())));
            }
            string appWriteError;
            bool appWritable = IsDirectoryWritable(AppDomain.CurrentDomain.BaseDirectory, out appWriteError);
            report.AppendLine("Portable app/log directory writable: " + (appWritable ? "yes" : "no · " + appWriteError));
            report.AppendLine("Primary recovery log: " + GetWinPeRecoveryLogPath());
            if (!string.IsNullOrWhiteSpace(lastWinPeRecoveryLogError))
                report.AppendLine("Recovery log write warning: " + lastWinPeRecoveryLogError);
            string tempPath = Path.GetTempPath();
            string tempWriteError;
            bool tempWritable = IsDirectoryWritable(tempPath, out tempWriteError);
            report.AppendLine("Temporary directory writable: " + tempPath + " · " + (tempWritable ? "yes" : "no · " + tempWriteError));
            report.AppendLine("Network: not checked in WinPE; update check is disabled.");
            report.AppendLine("Storage/DiskImage commands: checking PowerShell/WMI availability (read-only; no disk enumeration or changes).");
            if (File.Exists(powershellPath)) {
                string script =
                    "$ErrorActionPreference='Continue'; " +
                    "try { $null=Get-CimInstance -ClassName Win32_OperatingSystem -ErrorAction Stop; 'WMI=available' } catch { 'WMI=unavailable: ' + $_.Exception.Message }; " +
                    "foreach ($n in @('Get-Disk','Get-Partition','Get-Volume','Format-Volume','Get-DiskImage','Mount-DiskImage','Dismount-DiskImage')) { " +
                    "if (Get-Command $n -ErrorAction SilentlyContinue) { 'CMDLET=' + $n + '|available' } else { 'CMDLET=' + $n + '|missing' } }";
                ProcessStartInfo psi = new ProcessStartInfo {
                    FileName = powershellPath,
                    Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " +
                        Convert.ToBase64String(Encoding.Unicode.GetBytes(script)),
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.Default,
                    StandardErrorEncoding = Encoding.Default,
                    CreateNoWindow = true
                };
                try {
                    string output;
                    string error;
                    int probeExitCode = RunProcessAndCapture(psi, out output, out error, 20000);
                    report.AppendLine("PowerShell/WMI probe exit code: " + probeExitCode.ToString(CultureInfo.InvariantCulture));
                    if (!string.IsNullOrWhiteSpace(output)) report.AppendLine(output.Trim());
                    if (!string.IsNullOrWhiteSpace(error)) report.AppendLine("Probe error: " + error.Trim());
                } catch (Exception ex) {
                    report.AppendLine("PowerShell/WMI probe failed: " + ex.Message);
                }
            } else {
                report.AppendLine("WMI/Storage cmdlets: NOT CHECKED because Windows PowerShell is unavailable.");
            }
            report.AppendLine();
            report.AppendLine("Feature gates: capture, WIM Apply, partition helper, and diagnostics are visible. ISO/VHDX/USB, image conversion, optional capture profiles, and update helpers are hidden in WinPE mode. Automatic shutdown is disabled.");
            report.AppendLine("Capture preflight checks administrator, selected paths/volumes, available space, active-Windows overlap, output lock, and mounted-WIM query. Locked source files cannot be exhaustively enumerated.");
            report.AppendLine("Apply preflight checks administrator, source image/index, target partition/volume and free space. Expanded image size cannot be estimated reliably from the compressed WIM.");
            report.AppendLine("Recovery logs are written beside the portable app and, where writable, beside the capture output or Apply source image. Keep the app/output on persistent media to retain logs after reboot.");
            report.AppendLine("Result estimates use source-volume usage without assuming compression savings; they are low-confidence planning estimates, not exact output sizes.");
            report.AppendLine("No DISM/WIM operation, disk inventory, USB operation, or network check is run by this diagnostics report.");
            return report.ToString();
        }

        private void ShowWinPeDiagnostics()
        {
            if (!isWinPe) return;
            string diagnosticText = BuildWinPeDiagnosticsReport();
            AppendWinPeRecoveryLog("=== Startup diagnostics ===\r\n" + diagnosticText);
            Rectangle workArea = Screen.FromControl(this).WorkingArea;
            Form dialog = new Form {
                Text = T("WinPE 시작 진단", "WinPE startup diagnostics"),
                Size = new Size(Math.Min(700, Math.Max(320, workArea.Width - 24)),
                    Math.Min(540, Math.Max(320, workArea.Height - 24))),
                MinimumSize = new Size(Math.Min(600, Math.Max(320, workArea.Width - 24)),
                    Math.Min(420, Math.Max(320, workArea.Height - 24))),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.Sizable
            };
            TextBox report = new TextBox {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                Font = new Font(FontFamily.GenericMonospace, 9),
                Text = diagnosticText
            };
            FlowLayoutPanel buttons = new FlowLayoutPanel {
                Dock = DockStyle.Bottom,
                Height = 42,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(6)
            };
            Button close = new Button { Text = T("닫기", "Close"), DialogResult = DialogResult.OK, Width = 90 };
            Button viewLog = new Button { Text = T("복구 로그 보기", "View recovery log"), Width = 140 };
            viewLog.Click += (s, e) => ShowWinPeRecoveryLog();
            buttons.Controls.Add(close);
            buttons.Controls.Add(viewLog);
            dialog.Controls.Add(report);
            dialog.Controls.Add(buttons);
            dialog.AcceptButton = close;
            ApplyThemeToForm(dialog);
            dialog.ShowDialog(this);
        }

        private void ShowWinPeRecoveryLog()
        {
            string path = GetWinPeRecoveryLogPath();
            StringBuilder contentsBuilder = new StringBuilder();
            List<string> availablePaths = new List<string> { path };
            if (!string.IsNullOrWhiteSpace(activeWinPeRecoveryLogPath))
                availablePaths.Add(activeWinPeRecoveryLogPath);
            foreach (string logPath in availablePaths.Distinct(StringComparer.OrdinalIgnoreCase)) {
                try {
                    if (!File.Exists(logPath)) continue;
                    if (contentsBuilder.Length > 0) contentsBuilder.AppendLine().AppendLine();
                    contentsBuilder.AppendLine("=== " + logPath + " ===");
                    contentsBuilder.Append(File.ReadAllText(logPath, Encoding.UTF8));
                } catch (Exception ex) {
                    contentsBuilder.AppendLine("Could not read " + logPath + ": " + ex.Message);
                }
            }
            string contents = contentsBuilder.Length == 0
                ? T("기본 복구 로그를 찾지 못했습니다. 지속 저장장치에 저장된 WimSplitter-WinPE.log를 찾아 열 수 있습니다.",
                    "The default recovery log was not found. Browse to a WimSplitter-WinPE.log on persistent storage.")
                : contentsBuilder.ToString();
            Rectangle workArea = Screen.FromControl(this).WorkingArea;
            Form dialog = new Form {
                Text = T("WinPE 복구 로그 · ", "WinPE recovery log · ") + path,
                Size = new Size(Math.Min(760, Math.Max(320, workArea.Width - 24)),
                    Math.Min(500, Math.Max(320, workArea.Height - 24))),
                StartPosition = FormStartPosition.CenterParent
            };
            TextBox view = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Text = contents };
            Panel buttons = new Panel { Dock = DockStyle.Bottom, Height = 40 };
            Button browse = new Button { Text = T("로그 파일 찾아보기...", "Browse log file..."), Location = new Point(8, 7), Size = new Size(150, 26) };
            browse.Click += (s, e) => {
                using (OpenFileDialog open = new OpenFileDialog {
                    Filter = "WinPE recovery logs (WimSplitter-WinPE.log)|WimSplitter-WinPE.log|Log files (*.log)|*.log|All files (*.*)|*.*",
                    CheckFileExists = true
                }) {
                    if (open.ShowDialog(dialog) != DialogResult.OK) return;
                    try {
                        view.Text = File.ReadAllText(open.FileName, Encoding.UTF8);
                        dialog.Text = T("WinPE 복구 로그 · ", "WinPE recovery log · ") + open.FileName;
                    } catch (Exception ex) {
                        MessageBox.Show(dialog, T("로그를 읽을 수 없습니다: ", "Could not read the log: ") + ex.Message,
                            T("로그 읽기 실패", "Log read failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            };
            buttons.Controls.Add(browse);
            dialog.Controls.Add(view);
            dialog.Controls.Add(buttons);
            ApplyThemeToForm(dialog);
            dialog.ShowDialog(this);
        }

        private static List<string> GetMissingWimlibRuntimeFiles(string applicationBaseDirectory, bool is64BitProcess)
        {
            string executablePath = ResolveWimlibExecutablePath(applicationBaseDirectory, is64BitProcess);
            string libraryPath = Path.Combine(Path.GetDirectoryName(executablePath), "libwim-15.dll");
            List<string> missingFiles = new List<string>();
            if (!File.Exists(executablePath)) missingFiles.Add(executablePath);
            if (!File.Exists(libraryPath)) missingFiles.Add(libraryPath);
            return missingFiles;
        }

        private static string QuoteCommandLineArgument(string value)
        {
            StringBuilder quoted = new StringBuilder();
            int backslashes = 0;
            quoted.Append('"');
            foreach (char c in value) {
                if (c == '\\') {
                    backslashes++;
                } else if (c == '"') {
                    quoted.Append('\\', (backslashes * 2) + 1);
                    quoted.Append('"');
                    backslashes = 0;
                } else {
                    quoted.Append('\\', backslashes);
                    backslashes = 0;
                    quoted.Append(c);
                }
            }
            quoted.Append('\\', backslashes * 2);
            quoted.Append('"');
            return quoted.ToString();
        }

        private static string BuildWimOptimizePreview(long sourceBytes, IEnumerable<WimImageIndexInfo> images, string indexLoadError, bool english)
        {
            List<WimImageIndexInfo> imageList = (images ?? Enumerable.Empty<WimImageIndexInfo>())
                .Where(image => image != null)
                .OrderBy(image => image.Index)
                .ToList();
            StringBuilder preview = new StringBuilder();
            if (english) {
                if (sourceBytes >= 0)
                    preview.AppendLine(string.Format(CultureInfo.CurrentCulture, "Source size: {0:N1} MiB ({1:N0} bytes)", (double)sourceBytes / (1024 * 1024), sourceBytes));
                else
                    preview.AppendLine("Source size: unavailable");
                preview.AppendLine("Image indexes: " + (string.IsNullOrWhiteSpace(indexLoadError) ? imageList.Count.ToString(CultureInfo.CurrentCulture) : "Unavailable in preview"));
            } else {
                if (sourceBytes >= 0)
                    preview.AppendLine(string.Format(CultureInfo.CurrentCulture, "원본 파일 크기: {0:N1} MiB ({1:N0} bytes)", (double)sourceBytes / (1024 * 1024), sourceBytes));
                else
                    preview.AppendLine("원본 파일 크기: 확인할 수 없음");
                preview.AppendLine("이미지 Index 수: " + (string.IsNullOrWhiteSpace(indexLoadError) ? imageList.Count.ToString(CultureInfo.CurrentCulture) : "미리보기에서 확인할 수 없음"));
            }

            if (!string.IsNullOrWhiteSpace(indexLoadError)) {
                preview.AppendLine(english ? "Index lookup note: " + indexLoadError : "Index 조회 안내: " + indexLoadError);
            } else if (imageList.Count > 0) {
                preview.AppendLine(english ? "Indexes and image names:" : "Index 및 이미지 이름:");
                foreach (WimImageIndexInfo image in imageList) {
                    string imageName = string.IsNullOrWhiteSpace(image.Name)
                        ? (english ? "(unnamed image)" : "(이름 없음)")
                        : image.Name.Trim();
                    preview.AppendLine(string.Format(CultureInfo.CurrentCulture, "  Index {0}: {1}", image.Index, imageName));
                }
            } else {
                preview.AppendLine(english ? "No image indexes were available in the preview." : "미리보기에서 이미지 Index를 확인하지 못했습니다.");
            }

            if (english) {
                preview.AppendLine("Output compression: Maximum (LZX, DISM /Compress:max)");
                preview.AppendLine("Output size/savings: No reliable estimate is available from metadata alone. Results depend on image contents, existing compression, and shared resources; the exact size is known only after export.");
                preview.AppendLine("This preview reads file metadata and image-index information only; it does not export or recompress the image.");
            } else {
                preview.AppendLine("출력 압축: 최대 (LZX, DISM /Compress:max)");
                preview.AppendLine("예상 출력 크기/절감량: 메타데이터만으로 신뢰할 수 있는 수치를 계산할 수 없습니다. 이미지 내용, 기존 압축 및 공유 리소스에 따라 달라지며 정확한 크기는 내보내기 후에 확인할 수 있습니다.");
                preview.AppendLine("이 미리보기는 파일 메타데이터와 이미지 Index만 조회하며 실제 내보내기/재압축은 수행하지 않습니다.");
            }
            return preview.ToString().TrimEnd();
        }

        private static List<string> BuildWimOptimizeExportArguments(string sourcePath, string destinationPath, IEnumerable<int> sourceIndexes)
        {
            if (string.IsNullOrWhiteSpace(sourcePath)) throw new ArgumentException("A source image path is required.", "sourcePath");
            if (string.IsNullOrWhiteSpace(destinationPath)) throw new ArgumentException("A destination image path is required.", "destinationPath");
            List<int> indexes = (sourceIndexes ?? Enumerable.Empty<int>()).Distinct().OrderBy(index => index).ToList();
            if (indexes.Count == 0 || indexes.Any(index => index <= 0))
                throw new ArgumentException("At least one positive source image index is required.", "sourceIndexes");

            List<string> commands = new List<string>();
            foreach (int index in indexes) {
                string command = "/Export-Image /SourceImageFile:" + QuoteCommandLineArgument(sourcePath) +
                    " /SourceIndex:" + index.ToString(CultureInfo.InvariantCulture) +
                    " /DestinationImageFile:" + QuoteCommandLineArgument(destinationPath);
                if (commands.Count == 0) command += " /Compress:max";
                commands.Add(command);
            }
            return commands;
        }

        private const int CaptureImageNameMaxLength = 255;
        private const int CaptureImageDescriptionMaxLength = 1024;

        private static string[] NormalizeCaptureMetadata(string imageName, string imageDescription)
        {
            string rawName = imageName ?? "";
            string rawDescription = imageDescription ?? "";
            if (rawName.Any(char.IsControl) || rawDescription.Any(char.IsControl)) {
                throw new ArgumentException("Image name and description cannot contain newline or control characters.");
            }

            string normalizedName = string.IsNullOrWhiteSpace(rawName) ? "CapturedImage" : rawName.Trim();
            string normalizedDescription = rawDescription.Trim();
            if (normalizedName.Length > CaptureImageNameMaxLength) {
                throw new ArgumentException("Image name cannot exceed " +
                    CaptureImageNameMaxLength.ToString(CultureInfo.InvariantCulture) + " characters.");
            }
            if (normalizedDescription.Length > CaptureImageDescriptionMaxLength) {
                throw new ArgumentException("Image description cannot exceed " +
                    CaptureImageDescriptionMaxLength.ToString(CultureInfo.InvariantCulture) + " characters.");
            }
            return new[] { normalizedName, normalizedDescription };
        }

        private static string BuildDismCaptureMetadataArguments(string imageName, string imageDescription)
        {
            string[] metadata = NormalizeCaptureMetadata(imageName, imageDescription);
            StringBuilder args = new StringBuilder();
            args.Append(" /Name:").Append(QuoteCommandLineArgument(metadata[0]));
            if (metadata[1].Length > 0) {
                args.Append(" /Description:").Append(QuoteCommandLineArgument(metadata[1]));
            }
            return args.ToString();
        }

        private static string BuildDismCaptureArguments(string sourceDirectory, string outputPath,
            string temporaryOutputPath, string imageName, string imageDescription, string compression,
            bool isAppend, string extraFlags)
        {
            StringBuilder args = new StringBuilder(isAppend ? "/Append-Image" : "/Capture-Image");
            args.Append(" /ImageFile:").Append(QuoteCommandLineArgument(isAppend ? outputPath : temporaryOutputPath));
            args.Append(" /CaptureDir:").Append(QuoteCommandLineArgument(sourceDirectory));
            args.Append(BuildDismCaptureMetadataArguments(imageName, imageDescription));
            if (!isAppend) args.Append(" /Compress:").Append(compression);
            if (!string.IsNullOrWhiteSpace(extraFlags)) args.Append(extraFlags);
            return args.ToString();
        }

        private static string BuildDismCaptureBatchMetadataArguments(string imageName, string imageDescription)
        {
            string[] metadata = NormalizeCaptureMetadata(imageName, imageDescription);
            foreach (string value in metadata) {
                if (value.IndexOfAny(new[] { '"', '%', '!' }) >= 0) {
                    throw new ArgumentException("Batch export cannot safely embed quotes, percent signs, or exclamation marks in image metadata.");
                }
            }
            StringBuilder args = new StringBuilder(" /Name:\"").Append(metadata[0]).Append('"');
            if (metadata[1].Length > 0) args.Append(" /Description:\"").Append(metadata[1]).Append('"');
            return args.ToString();
        }

        private static string BuildWimlibCaptureArguments(string sourceDirectory, string outputPath,
            string imageName, string imageDescription, string compression, bool isAppend,
            string configPath, int threads, bool integrity, bool bootable)
        {
            string[] metadata = NormalizeCaptureMetadata(imageName, imageDescription);
            StringBuilder args = new StringBuilder(isAppend ? "append " : "capture ");
            args.Append(QuoteCommandLineArgument(sourceDirectory)).Append(' ');
            args.Append(QuoteCommandLineArgument(outputPath)).Append(' ');
            args.Append(QuoteCommandLineArgument(metadata[0]));
            if (metadata[1].Length > 0) args.Append(' ').Append(QuoteCommandLineArgument(metadata[1]));
            if (!isAppend) {
                string wimlibCompression = compression == "max" ? "LZX" : (compression == "fast" ? "XPRESS" : "none");
                args.Append(" --compress=").Append(wimlibCompression);
            }
            args.Append(" --threads=").Append(Math.Max(1, threads).ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrEmpty(configPath)) {
                args.Append(" --config=").Append(QuoteCommandLineArgument(configPath));
            }
            if (integrity) args.Append(" --check");
            if (!isAppend && bootable) args.Append(" --boot");
            return args.ToString();
        }

        private string BuildCapturePurposeGuidance(bool deployment)
        {
            if (deployment) {
                return T(
                    "배포용 이미지 안내\n\n" +
                    "• 여러 PC에 일반화하여 배포할 이미지라면 Sysprep의 Generalize/OOBE가 장치별 상태를 정리하고 첫 실행 설정을 준비하는 데 필요할 수 있습니다. 앱·드라이버·라이선스 호환성을 먼저 확인하고 원본을 별도 백업하세요.\n" +
                    "• 필요한 경우 대상 Windows에서 %WINDIR%\\System32\\Sysprep\\Sysprep.exe를 직접 실행하고, System Cleanup Action은 OOBE, Generalize를 선택한 뒤 Shutdown으로 종료합니다. Sysprep은 이 앱이 실행하지 않습니다.\n" +
                    "• 종료 후 WinPE로 부팅해 Windows 볼륨과 별도 저장 볼륨을 확인하고, WinPE 배치 키트의 WinPE_Capture.bat로 오프라인 캡처하는 방법을 권장합니다. 이 키트는 /CheckIntegrity 및 /Verify를 사용합니다.\n\n" +
                    "아래 [캡처 시작]은 현재 선택한 원본 폴더를 캡처할 뿐이며, Sysprep 실행이나 재부팅/WinPE 진입을 하지 않습니다.",
                    "Deployment image guidance\n\n" +
                    "• If you need a generalized image for multiple PCs, Sysprep Generalize/OOBE may be needed to prepare device-specific state and first-run setup. Check app, driver, and licensing compatibility, and keep a separate backup first.\n" +
                    "• If appropriate, run %WINDIR%\\System32\\Sysprep\\Sysprep.exe manually in the target Windows installation: choose OOBE, enable Generalize, then choose Shutdown. This app never runs Sysprep.\n" +
                    "• After shutdown, boot into WinPE, confirm the Windows and separate destination volumes, and use WinPE Batch Kit's WinPE_Capture.bat for an offline capture. The kit uses /CheckIntegrity and /Verify.\n\n" +
                    "[Start Capture] captures only the selected source folder. It does not run Sysprep, restart, or boot WinPE.");
            }

            return T(
                "백업용 이미지 안내\n\n" +
                "• 현재 계정·설정·앱 상태를 보존하는 백업에는 Sysprep/Generalize를 실행하지 마세요. 일반화는 Windows 설치 상태를 바꾸고 OOBE를 다시 준비하므로 백업 목적과 맞지 않을 수 있습니다.\n" +
                "• WIM 캡처는 선택한 파일/폴더의 이미지이며 파티션 표, EFI/부팅 구성까지 포함하는 전체 디스크 백업은 아닙니다. 일관성이 중요하면 WinPE에서 오프라인 캡처를 고려하세요. 실행 중 Windows를 캡처하면 사용 중인 파일이 바뀔 수 있습니다.\n" +
                "• 캡처 후 무결성/검증 옵션과 WIM 정보 보기로 결과를 확인할 수 있습니다.",
                "Backup image guidance\n\n" +
                "• Do not run Sysprep/Generalize when the goal is to preserve the current accounts, settings, and app state. Generalize changes the Windows installation and prepares OOBE, so it may be unsuitable for backups.\n" +
                "• A WIM captures the selected files/folder; it is not a full-disk backup of the partition table, EFI, or boot configuration. For consistency, consider an offline WinPE capture. Files may change while capturing a running Windows installation.\n" +
                "• After capture, use the integrity/verification options and WIM Info to review the result.");
        }

        private DeploymentAuditResult InspectDeploymentSourceReadOnly(string sourceDirectory)
        {
            DeploymentAuditResult result = new DeploymentAuditResult {
                InteractiveSession = Environment.UserInteractive
            };
            string fullSource = Path.GetFullPath(sourceDirectory);
            string windowsDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            try {
                result.CapturesActiveWindows = !string.IsNullOrEmpty(windowsDirectory) &&
                    (string.Equals(fullSource.TrimEnd('\\'), windowsDirectory.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) ||
                     IsCaptureOutputInsideSource(fullSource, windowsDirectory));
            } catch { }

            string usersDirectory = Path.Combine(fullSource, "Users");
            if (Directory.Exists(usersDirectory)) {
                foreach (string profileDirectory in Directory.GetDirectories(usersDirectory, "*", SearchOption.TopDirectoryOnly)) {
                    string name = Path.GetFileName(profileDirectory);
                    if (name.Equals("Public", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("Default", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("Default User", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("All Users", StringComparison.OrdinalIgnoreCase)) continue;
                    result.UserProfileCount++;
                    foreach (string knownFolder in new[] { "Desktop", "Documents", "Downloads", "Pictures", "Videos" }) {
                        if (Directory.Exists(Path.Combine(profileDirectory, knownFolder))) {
                            result.PersonalDataDirectoryCount++;
                        }
                    }
                }
            }

            List<string> answerFiles = new List<string>();
            string[] directAnswerFiles = {
                Path.Combine(fullSource, "autounattend.xml"),
                Path.Combine(fullSource, "unattend.xml"),
                Path.Combine(fullSource, "Windows", "Panther", "unattend.xml"),
                Path.Combine(fullSource, "Windows", "Panther", "Unattend", "unattend.xml"),
                Path.Combine(fullSource, "Windows", "System32", "Sysprep", "unattend.xml")
            };
            foreach (string path in directAnswerFiles) {
                if (File.Exists(path) && !answerFiles.Contains(path, StringComparer.OrdinalIgnoreCase)) answerFiles.Add(path);
            }
            string rootPanther = Path.Combine(fullSource, "Panther");
            if (Directory.Exists(rootPanther)) {
                foreach (string path in Directory.GetFiles(rootPanther, "unattend*.xml", SearchOption.TopDirectoryOnly)) {
                    if (!answerFiles.Contains(path, StringComparer.OrdinalIgnoreCase)) answerFiles.Add(path);
                }
            }
            foreach (string answerFile in answerFiles) {
                try {
                    FileInfo info = new FileInfo(answerFile);
                    if (info.Length > 2L * 1024L * 1024L) continue;
                    string content = File.ReadAllText(answerFile, Encoding.UTF8);
                    if (Regex.IsMatch(content, @"<(?:ProductKey|Key)\b[^>]*>[\s\S]{0,512}?</(?:ProductKey|Key)\s*>", RegexOptions.IgnoreCase) ||
                        Regex.IsMatch(content, @"<AdministratorPassword\b|<AutoLogon\b", RegexOptions.IgnoreCase)) {
                        result.ProductKeyRiskCount++;
                    }
                } catch {
                    result.ProductKeyRiskCount++;
                }
            }

            string tasksDirectory = Path.Combine(fullSource, "Windows", "System32", "Tasks");
            if (Directory.Exists(tasksDirectory)) {
                Stack<string> pending = new Stack<string>();
                pending.Push(tasksDirectory);
                while (pending.Count > 0 && result.ScheduledTaskRiskCount < 10000) {
                    string current = pending.Pop();
                    foreach (string file in Directory.GetFiles(current, "*", SearchOption.TopDirectoryOnly)) {
                        result.ScheduledTaskRiskCount++;
                    }
                    foreach (string subdirectory in Directory.GetDirectories(current, "*", SearchOption.TopDirectoryOnly)) {
                        DirectoryInfo info = new DirectoryInfo(subdirectory);
                        if ((info.Attributes & FileAttributes.ReparsePoint) != 0 ||
                            subdirectory.StartsWith(Path.Combine(tasksDirectory, "Microsoft"), StringComparison.OrdinalIgnoreCase)) continue;
                        pending.Push(subdirectory);
                    }
                }
            }
            return result;
        }

        private string FormatDeploymentAudit(DeploymentAuditResult result)
        {
            StringBuilder report = new StringBuilder();
            report.AppendLine(T("읽기 전용 배포 이미지 사전 검사 (내용/경로 원문은 저장하지 않음)", "Read-only deployment image preflight (raw content/paths are not stored)"));
            report.AppendLine(T("• 현재 로그인 세션: ", "• Interactive session: ") +
                (result.InteractiveSession ? T("있음", "present") : T("확인 안 됨", "not detected")));
            report.AppendLine(T("• 캡처에 현재 실행 중인 Windows 포함 가능성: ", "• May include the currently running Windows installation: ") +
                (result.CapturesActiveWindows ? T("예", "yes") : T("아니오/확인 불가", "no/not detected")));
            report.AppendLine(string.Format(T("• 사용자 프로필 수: {0}", "• User profile count: {0}"), result.UserProfileCount));
            report.AppendLine(string.Format(T("• 개인 데이터 폴더 존재 수(Desktop/Documents/Downloads/Pictures/Videos): {0}",
                "• Personal-data folders present (Desktop/Documents/Downloads/Pictures/Videos): {0}"), result.PersonalDataDirectoryCount));
            report.AppendLine(string.Format(T("• 응답 파일의 제품 키/자동 로그인/관리자 암호 위험 파일 수: {0}",
                "• Answer files with product-key/auto-logon/admin-password risk markers: {0}"), result.ProductKeyRiskCount));
            report.AppendLine(string.Format(T("• Windows 예약 작업 파일 수(최대 10,000개 조사): {0}",
                "• Windows scheduled-task files inspected (capped at 10,000): {0}"), result.ScheduledTaskRiskCount));
            report.AppendLine(T("\n이 검사는 제한된 위치만 읽습니다. 열린 세션/자격 증명/예약 작업의 안전성을 완전히 증명하지 않으며 값을 출력하거나 기록하지 않습니다. 재배포 전 Sysprep/Generalize 및 라이선스·앱 적합성은 별도로 검토하세요.",
                "\nThis scan reads only a limited set of locations. It cannot prove session, credential, or scheduled-task safety; it never displays or records secret values. Review Sysprep/Generalize, licensing, and app suitability separately before redistribution."));
            if (result.CapturesActiveWindows || result.UserProfileCount > 0 ||
                result.PersonalDataDirectoryCount > 0 || result.ProductKeyRiskCount > 0 ||
                result.ScheduledTaskRiskCount > 0) {
                report.AppendLine(T("\n경고: 배포에 부적합할 수 있는 개인 상태/데이터가 포함될 수 있습니다.", "\nWarning: the source may contain personal state or data unsuitable for deployment."));
            }
            return report.ToString().TrimEnd();
        }

        private void ShowCapturePurposeGuidance()
        {
            bool deployment = cmbCapPurpose.SelectedIndex == 0;
            MessageBox.Show(BuildCapturePurposeGuidance(deployment),
                T("캡처 목적 안내", "Capture purpose guidance"),
                MessageBoxButtons.OK,
                deployment ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }

        private static bool IsCaptureOutputInsideSource(string sourceDir, string outputPath)
        {
            string sourceFullPath = Path.GetFullPath(sourceDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string outputFullPath = Path.GetFullPath(outputPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string sourcePrefix = sourceFullPath + Path.DirectorySeparatorChar;
            return string.Equals(sourceFullPath, outputFullPath, StringComparison.OrdinalIgnoreCase) ||
                outputFullPath.StartsWith(sourcePrefix, StringComparison.OrdinalIgnoreCase);
        }

        private static DriveInfo FindDriveForPath(string path)
        {
            try {
                string root = Path.GetPathRoot(Path.GetFullPath(path));
                foreach (DriveInfo drive in DriveInfo.GetDrives()) {
                    try {
                        if (drive.IsReady && string.Equals(drive.RootDirectory.FullName, root, StringComparison.OrdinalIgnoreCase))
                            return drive;
                    } catch { }
                }
            } catch { }
            return null;
        }

        private static string QueryCaptureMountedImageState(string sourceDirectory, string outputWim, out bool mountedOutput)
        {
            mountedOutput = false;
            string dismPath = Path.Combine(Environment.SystemDirectory, "dism.exe");
            if (!File.Exists(dismPath)) return "DISM unavailable; mount state not checked.";
            try {
                ProcessStartInfo psi = new ProcessStartInfo {
                    FileName = dismPath,
                    Arguments = "/Get-MountedWimInfo",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.Default,
                    StandardErrorEncoding = Encoding.Default,
                    CreateNoWindow = true
                };
                string output;
                string error;
                int exitCode;
                using (Process process = new Process { StartInfo = psi }) {
                    process.Start();
                    output = process.StandardOutput.ReadToEnd();
                    error = process.StandardError.ReadToEnd();
                    process.WaitForExit();
                    exitCode = process.ExitCode;
                }
                if (exitCode != 0) return "DISM mount-state query failed (ExitCode " + exitCode.ToString(CultureInfo.InvariantCulture) + "): " + error.Trim();
                List<MountedWimInfo> mounted = ParseMountedWimInfo(output);
                string sourceConflict = "";
                foreach (MountedWimInfo entry in mounted) {
                    string imagePath = "";
                    try { imagePath = Path.GetFullPath(entry.ImageFile); } catch { }
                    if (!string.IsNullOrEmpty(outputWim) && !string.IsNullOrEmpty(imagePath) &&
                        string.Equals(imagePath, Path.GetFullPath(outputWim), StringComparison.OrdinalIgnoreCase)) {
                        mountedOutput = true;
                    }
                    try {
                        if (!string.IsNullOrEmpty(entry.MountDirectory) &&
                            AreDirectoriesOverlapping(sourceDirectory, entry.MountDirectory))
                            sourceConflict = entry.MountDirectory;
                    } catch { }
                }
                if (mountedOutput) return "Selected output WIM is registered as mounted.";
                if (!string.IsNullOrEmpty(sourceConflict)) return "Source overlaps a DISM mount directory: " + sourceConflict;
                return "DISM query succeeded; no source/output mount overlap was found.";
            } catch (Exception ex) {
                return "DISM mount-state query unavailable: " + ex.Message;
            }
        }

        private CapturePreflightEstimate BuildCapturePreflightEstimate(string sourceDirectory, string outputWim,
            bool appendToExisting, string compression)
        {
            CapturePreflightEstimate result = new CapturePreflightEstimate {
                IsAdministrator = IsCurrentUserAdministrator(),
                SourceExists = Directory.Exists(sourceDirectory),
                OutputExists = File.Exists(outputWim),
                OutputLockStatus = "not applicable",
                MountedImageStatus = "not checked"
            };
            string outputDirectory = Path.GetDirectoryName(Path.GetFullPath(outputWim));
            string tempDirectory = Path.GetTempPath();
            result.OutputDirectoryExists = Directory.Exists(outputDirectory);
            DriveInfo sourceDrive = FindDriveForPath(sourceDirectory);
            DriveInfo outputDrive = FindDriveForPath(outputDirectory);
            DriveInfo tempDrive = FindDriveForPath(tempDirectory);
            result.SourceVolumeAvailable = sourceDrive != null;
            result.OutputVolumeAvailable = outputDrive != null;
            string outputWriteError;
            result.OutputVolumeWritable = result.OutputDirectoryExists && IsDirectoryWritable(outputDirectory, out outputWriteError);
            string tempWriteError;
            result.TempDirectoryWritable = IsDirectoryWritable(tempDirectory, out tempWriteError);
            long sourceFreeBytes = -1;
            if (sourceDrive != null) {
                try {
                    sourceFreeBytes = sourceDrive.AvailableFreeSpace;
                    result.SourceVolumeUsedBytes = Math.Max(0, sourceDrive.TotalSize - sourceFreeBytes);
                    result.SourceUsageKnown = true;
                } catch { }
            }
            if (outputDrive != null) {
                try { result.OutputAvailableBytes = outputDrive.AvailableFreeSpace; } catch { result.OutputVolumeAvailable = false; }
            }
            if (tempDrive != null) {
                try { result.TempAvailableBytes = tempDrive.AvailableFreeSpace; } catch { result.TempDirectoryWritable = false; }
            }
            if (result.OutputExists) {
                try {
                    result.ExistingOutputBytes = new FileInfo(outputWim).Length;
                    using (FileStream outputProbe = new FileStream(outputWim, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) {
                        result.OutputLockStatus = "exclusive open probe passed";
                    }
                } catch (Exception ex) {
                    result.OutputLocked = true;
                    result.OutputLockStatus = "not writable or locked: " + ex.Message;
                }
            } else {
                result.OutputLockStatus = "new output path";
            }
            try {
                string systemRoot = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                string sourceRoot = Path.GetPathRoot(Path.GetFullPath(sourceDirectory));
                string systemVolumeRoot = Path.GetPathRoot(Path.GetFullPath(Environment.SystemDirectory));
                result.SourceIsActiveWindows = (!string.IsNullOrWhiteSpace(systemRoot) &&
                    AreDirectoriesOverlapping(sourceDirectory, systemRoot)) ||
                    (!string.IsNullOrWhiteSpace(sourceRoot) &&
                     string.Equals(sourceRoot, systemVolumeRoot, StringComparison.OrdinalIgnoreCase));
            } catch { }
            result.PlannedBytes = result.SourceUsageKnown
                ? GetConservativeCaptureBudget(result.SourceVolumeUsedBytes,
                    appendToExisting && result.OutputExists ? result.ExistingOutputBytes : 0, appendToExisting)
                : 0;
            result.MountedImageStatus = QueryCaptureMountedImageState(sourceDirectory, outputWim, out result.MountedOutputConflict);

            if (!result.IsAdministrator) result.BlockingReason = "Administrator privileges are required for WinPE capture.";
            else if (!result.SourceExists) result.BlockingReason = "The selected source directory is unavailable.";
            else if (!result.SourceVolumeAvailable) result.BlockingReason = "The source volume cannot be identified; WinPE preflight cannot verify its active state.";
            else if (!result.OutputDirectoryExists) result.BlockingReason = "The output directory does not exist.";
            else if (!result.OutputVolumeAvailable) result.BlockingReason = "The output volume cannot be identified; WinPE preflight cannot verify free space.";
            else if (!result.OutputVolumeWritable) result.BlockingReason = "The output directory is not writable.";
            else if (!result.TempDirectoryWritable) result.BlockingReason = "The temporary directory is not writable.";
            else if (result.OutputLocked) result.BlockingReason = "The existing output WIM cannot be opened exclusively for replacement/append.";
            else if (result.MountedOutputConflict) result.BlockingReason = "The selected output WIM is already mounted by DISM.";
            else if (result.OutputVolumeAvailable && result.OutputAvailableBytes == 0) result.BlockingReason = "The output volume reports no free space.";

            StringBuilder report = new StringBuilder();
            report.AppendLine("WinPE capture preflight");
            report.AppendLine("Administrator: " + (result.IsAdministrator ? "PASS" : "BLOCK"));
            report.AppendLine("Source: " + sourceDirectory + " · " + (result.SourceExists ? "available" : "MISSING"));
            report.AppendLine("Source volume: " + (sourceDrive == null ? "unknown/unavailable" :
                string.Format(CultureInfo.InvariantCulture, "{0} · used {1:N1} GB · free {2}",
                    sourceDrive.Name, result.SourceVolumeUsedBytes / 1073741824.0,
                    sourceFreeBytes < 0 ? "unknown" : (sourceFreeBytes / 1073741824.0).ToString("N1", CultureInfo.InvariantCulture) + " GB")));
            report.AppendLine("Source on active Windows volume: " + (result.SourceIsActiveWindows ? "YES · live files may change" : "not detected"));
            report.AppendLine("Output: " + outputWim + (result.OutputExists ? " · existing file" : " · new file"));
            report.AppendLine("Output directory: " + outputDirectory + " · exists " + result.OutputDirectoryExists + " · writable " + result.OutputVolumeWritable);
            report.AppendLine("Output volume free: " + (result.OutputVolumeAvailable
                ? (result.OutputAvailableBytes / 1073741824.0).ToString("N1", CultureInfo.InvariantCulture) + " GB"
                : "unknown"));
            report.AppendLine("Temporary directory: " + tempDirectory + " · writable " + result.TempDirectoryWritable +
                " · free " + (tempDrive == null ? "unknown" :
                    (result.TempAvailableBytes / 1073741824.0).ToString("N1", CultureInfo.InvariantCulture) + " GB"));
            report.AppendLine("Existing target lock check: " + result.OutputLockStatus);
            report.AppendLine("DISM mount state: " + result.MountedImageStatus);
            report.AppendLine("Compression: " + compression + " · estimate confidence: LOW");
            report.AppendLine("Planning budget: " + (result.SourceUsageKnown
                ? (result.PlannedBytes / 1073741824.0).ToString("N1", CultureInfo.InvariantCulture) + " GB"
                : "not available"));
            report.AppendLine("Estimate method: source-volume used space; compression savings are not credited. For append, the existing WIM size (including current indexes) is added. This is not an exact output-size prediction.");
            report.AppendLine("Open source handles cannot be enumerated reliably; locked files may still fail during capture. Mount query is read-only. Boot files/bcdboot are not part of capture.");
            if (result.OutputVolumeAvailable && result.SourceUsageKnown && result.OutputAvailableBytes < result.PlannedBytes)
                report.AppendLine("WARNING: free space is below the low-confidence planning budget. No estimate-based block is applied; inspect the target and continue only if adequate.");
            result.Report = report.ToString().TrimEnd();
            return result;
        }

        private bool ConfirmWinPeCapturePreflight(string sourceDirectory, string outputWim, bool appendToExisting, string compression)
        {
            if (!isWinPe) return true;
            CapturePreflightEstimate result = BuildCapturePreflightEstimate(sourceDirectory, outputWim, appendToExisting, compression);
            AppendWinPeRecoveryLog("=== Capture preflight ===\r\n" + result.Report);
            if (!string.IsNullOrEmpty(result.BlockingReason)) {
                MessageBox.Show(this, result.Report + "\r\n\r\nBLOCKED: " + result.BlockingReason,
                    T("WinPE 캡처 사전 검사 차단", "WinPE capture preflight blocked"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            return MessageBox.Show(this, result.Report + "\r\n\r\n" +
                T("이 검사는 정확한 용량 또는 열린 원본 파일 핸들을 보증하지 않습니다. 내용을 확인하고 캡처를 시작하시겠습니까?",
                    "This check cannot guarantee exact output size or enumerate all open source file handles. Review the report and start capture?"),
                T("WinPE 캡처 사전 검사", "WinPE capture preflight"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        private bool ConfirmWinPeApplyPreflight(string sourceImage, string imageIndex, string imageName,
            string applyDirectory, DiskPartitionInfo targetPartition)
        {
            if (!isWinPe) return true;
            bool administrator = IsCurrentUserAdministrator();
            bool sourceExists = File.Exists(sourceImage);
            bool targetExists = Directory.Exists(applyDirectory);
            long sourceBytes = 0;
            string sourceSize = "unavailable";
            if (sourceExists) {
                try {
                    sourceBytes = new FileInfo(sourceImage).Length;
                    sourceSize = (sourceBytes / 1073741824.0).ToString("N1", CultureInfo.InvariantCulture) + " GB";
                } catch { sourceExists = false; }
            }

            DriveInfo targetDrive = FindDriveForPath(applyDirectory);
            bool targetVolumeAvailable = targetDrive != null;
            long targetFreeBytes = -1;
            if (targetDrive != null) {
                try { targetFreeBytes = targetDrive.AvailableFreeSpace; }
                catch { targetVolumeAvailable = false; }
            }
            string blockingReason = !administrator ? "Administrator privileges are required for WinPE image apply." :
                (!sourceExists ? "The selected source image is missing or its metadata cannot be read." :
                (!targetExists ? "The selected apply directory is unavailable." :
                (targetPartition == null ? "The target is not mapped to a verified local partition." :
                (!targetVolumeAvailable ? "The target volume cannot be inspected for available space." :
                (targetFreeBytes == 0 ? "The target volume reports no free space." : null)))));

            StringBuilder report = new StringBuilder();
            report.AppendLine("WinPE Apply preflight");
            report.AppendLine("Administrator: " + (administrator ? "PASS" : "BLOCK"));
            report.AppendLine("Source image: " + sourceImage + " · " + (sourceExists ? sourceSize : "MISSING/UNREADABLE"));
            report.AppendLine("Selected image: Index " + (imageIndex ?? "") + " · " + (imageName ?? ""));
            report.AppendLine("Target: " + applyDirectory + " · " + (targetExists ? "available" : "MISSING"));
            report.AppendLine("Target partition: " + (targetPartition == null ? "not mapped" : GetApplyPartitionDisplay(targetPartition)));
            report.AppendLine("Target volume: " + (targetDrive == null ? "unknown/unavailable" : targetDrive.Name));
            report.AppendLine("Target free space: " + (targetFreeBytes < 0
                ? "unknown"
                : (targetFreeBytes / 1073741824.0).ToString("N1", CultureInfo.InvariantCulture) + " GB"));
            report.AppendLine("Capacity estimate: low-confidence; the source image file size is not the installed size. DISM metadata does not reliably predict the expanded target size. Check the selected edition's requirements and leave additional working space.");
            if (targetFreeBytes >= 0 && sourceBytes > targetFreeBytes)
                report.AppendLine("WARNING: free space is below the compressed source-image size; this is not an exact Apply requirement, but the target must be checked carefully.");
            report.AppendLine("No DISM Apply or disk write has been run by this preflight.");
            AppendWinPeRecoveryLog("=== Apply preflight ===\r\n" + report.ToString().TrimEnd());
            if (!string.IsNullOrEmpty(blockingReason)) {
                MessageBox.Show(this, report.ToString() + "\r\n\r\nBLOCKED: " + blockingReason,
                    T("WinPE 적용 사전 검사 차단", "WinPE Apply preflight blocked"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            return MessageBox.Show(this, report.ToString() + "\r\n\r\n" +
                T("용량은 보장되지 않습니다. 대상과 백업을 확인하고 이미지 적용을 계속하시겠습니까?",
                    "Capacity is not guaranteed. Verify the target and backups before continuing with image apply."),
                T("WinPE 적용 사전 검사", "WinPE Apply preflight"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        private static bool AreDirectoriesOverlapping(string firstDirectory, string secondDirectory)
        {
            string first = Path.GetFullPath(firstDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string second = Path.GetFullPath(secondDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string firstPrefix = first + Path.DirectorySeparatorChar;
            string secondPrefix = second + Path.DirectorySeparatorChar;
            return string.Equals(first, second, StringComparison.OrdinalIgnoreCase) ||
                first.StartsWith(secondPrefix, StringComparison.OrdinalIgnoreCase) ||
                second.StartsWith(firstPrefix, StringComparison.OrdinalIgnoreCase);
        }

        private string CreateTemporaryCapturePath(string outputPath)
        {
            string fullOutputPath = Path.GetFullPath(outputPath);
            string outputDirectory = Path.GetDirectoryName(fullOutputPath);
            string outputName = Path.GetFileName(fullOutputPath);
            string tempPath;
            do {
                tempPath = Path.Combine(outputDirectory, "." + outputName + ".capture-" + Guid.NewGuid().ToString("N") + ".tmp.wim");
            } while (File.Exists(tempPath) || Directory.Exists(tempPath));
            return tempPath;
        }

        private void CommitTemporaryCapture(string tempPath, string outputPath, bool outputExisted,
            long originalLength, DateTime originalLastWriteUtc)
        {
            string tempDirectory = Path.GetDirectoryName(Path.GetFullPath(tempPath));
            string outputDirectory = Path.GetDirectoryName(Path.GetFullPath(outputPath));
            if (!string.Equals(tempDirectory, outputDirectory, StringComparison.OrdinalIgnoreCase)) {
                throw new IOException(T("임시 이미지와 대상 이미지가 같은 폴더에 있지 않아 안전한 교체를 할 수 없습니다.",
                    "The temporary image is not beside the target, so a safe replacement cannot be guaranteed."));
            }
            if (!File.Exists(tempPath)) throw new FileNotFoundException("The temporary capture image was not created.", tempPath);

            if (outputExisted) {
                if (!File.Exists(outputPath)) {
                    throw new IOException(T("캡처 중 기존 대상 이미지가 사라져 교체를 중단했습니다.",
                        "The existing target image disappeared during capture; replacement was stopped."));
                }
                FileInfo current = new FileInfo(outputPath);
                if (current.Length != originalLength || current.LastWriteTimeUtc != originalLastWriteUtc) {
                    throw new IOException(T("캡처 중 대상 이미지가 변경되어 기존 파일을 덮어쓰지 않았습니다.",
                        "The target image changed during capture; it was not overwritten."));
                }
                File.Replace(tempPath, outputPath, null);
            } else {
                if (File.Exists(outputPath) || Directory.Exists(outputPath)) {
                    throw new IOException(T("캡처 중 같은 이름의 대상이 생성되어 덮어쓰지 않았습니다.",
                        "A target appeared during capture; it was not overwritten."));
                }
                File.Move(tempPath, outputPath);
            }
        }

        private void DeleteTemporaryCapture(string tempPath)
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }

        private List<WimImageIndexInfo> ParseWimImageIndexes(string output)
        {
            List<WimImageIndexInfo> images = new List<WimImageIndexInfo>();
            WimImageIndexInfo current = null;
            foreach (string rawLine in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) {
                string line = rawLine.Trim();
                Match indexMatch = Regex.Match(line, @"^(?:Index|인덱스)\s*:\s*(\d+)", RegexOptions.IgnoreCase);
                if (indexMatch.Success) {
                    if (current != null) images.Add(current);
                    int index;
                    if (int.TryParse(indexMatch.Groups[1].Value, out index) && index > 0) {
                        current = new WimImageIndexInfo {
                            Index = index,
                            Name = T("이름 확인 불가", "Name unavailable"),
                            Description = "",
                            Architecture = "",
                            Version = ""
                        };
                    } else {
                        current = null;
                    }
                    continue;
                }
                if (current == null) continue;
                Match nameMatch = Regex.Match(line, @"^(?:Name|이름)\s*:\s*(.+)$", RegexOptions.IgnoreCase);
                if (nameMatch.Success) {
                    string imageName = nameMatch.Groups[1].Value.Trim();
                    if (!string.IsNullOrEmpty(imageName)) current.Name = imageName;
                    continue;
                }
                Match descriptionMatch = Regex.Match(line, @"^(?:Description|설명)\s*:\s*(.*)$", RegexOptions.IgnoreCase);
                if (descriptionMatch.Success) { current.Description = descriptionMatch.Groups[1].Value.Trim(); continue; }
                Match architectureMatch = Regex.Match(line, @"^(?:Architecture|아키텍처)\s*:\s*(.*)$", RegexOptions.IgnoreCase);
                if (architectureMatch.Success) { current.Architecture = architectureMatch.Groups[1].Value.Trim(); continue; }
                Match versionMatch = Regex.Match(line, @"^(?:Version|버전)\s*:\s*(.*)$", RegexOptions.IgnoreCase);
                if (versionMatch.Success) current.Version = versionMatch.Groups[1].Value.Trim();
            }
            if (current != null) images.Add(current);
            return images;
        }

        private static WimImageIndexInfo SelectCapturedImageIndexInfo(IEnumerable<WimImageIndexInfo> images, bool isAppend)
        {
            List<WimImageIndexInfo> ordered = (images ?? Enumerable.Empty<WimImageIndexInfo>())
                .Where(image => image != null)
                .OrderBy(image => image.Index)
                .ToList();
            if (ordered.Count == 0) return null;
            if (isAppend) return ordered[ordered.Count - 1];
            return ordered.FirstOrDefault(image => image.Index == 1) ?? (ordered.Count == 1 ? ordered[0] : null);
        }

        private static string BuildWimInfoFailure(int exitCode, string standardOutput, string standardError)
        {
            string details = (standardError ?? "").Trim();
            string output = (standardOutput ?? "").Trim();
            if (!string.IsNullOrEmpty(output)) details = string.IsNullOrEmpty(details) ? output : details + Environment.NewLine + output;
            if (string.IsNullOrEmpty(details)) details = "DISM returned no diagnostic output.";
            if (details.Length > 1600) details = details.Substring(0, 1600) + "...";
            return string.Format(CultureInfo.InvariantCulture, "DISM /Get-WimInfo failed (exit code {0}).{1}{2}",
                exitCode, Environment.NewLine, details);
        }

        private WimImageIndexInfo QueryWimImageDetails(string imagePath, WimImageIndexInfo image)
        {
            ProcessStartInfo psi = new ProcessStartInfo {
                FileName = "dism.exe",
                Arguments = "/Get-WimInfo /WimFile:" + QuoteCommandLineArgument(imagePath) +
                    " /Index:" + image.Index.ToString(CultureInfo.InvariantCulture),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.Default,
                StandardErrorEncoding = Encoding.Default,
                CreateNoWindow = true
            };
            string output;
            string error;
            int exitCode = RunProcessAndCapture(psi, out output, out error);
            if (exitCode != 0) throw new InvalidOperationException(BuildWimInfoFailure(exitCode, output, error));
            List<WimImageIndexInfo> details = ParseWimImageIndexes(output);
            if (details.Count == 0) throw new InvalidOperationException(T("선택한 Index의 상세 정보를 DISM 출력에서 찾지 못했습니다.", "DISM returned no details for the selected Index."));
            WimImageIndexInfo detail = details.FirstOrDefault(x => x.Index == image.Index);
            if (detail == null) {
                throw new InvalidOperationException(T("DISM 상세 정보의 Index가 현재 선택과 일치하지 않습니다.", "DISM returned details for an Index that does not match the current selection."));
            }
            if (string.IsNullOrWhiteSpace(detail.Name)) detail.Name = image.Name;
            if (string.IsNullOrWhiteSpace(detail.Description)) detail.Description = image.Description;
            if (string.IsNullOrWhiteSpace(detail.Architecture)) detail.Architecture = image.Architecture;
            if (string.IsNullOrWhiteSpace(detail.Version)) detail.Version = image.Version;
            return detail;
        }

        private string FormatWimImageDetails(WimImageIndexInfo image)
        {
            if (image == null) return T("이미지를 선택하면 Windows 이미지 정보가 표시됩니다.", "Select an image to view its Windows image information.");
            List<string> lines = new List<string> {
                T("에디션/이름: ", "Edition/Name: ") + image.Name
            };
            if (!string.IsNullOrWhiteSpace(image.Description))
                lines.Add(T("설명: ", "Description: ") + image.Description);
            if (!string.IsNullOrWhiteSpace(image.Architecture))
                lines.Add(T("아키텍처: ", "Architecture: ") + image.Architecture);
            if (!string.IsNullOrWhiteSpace(image.Version))
                lines.Add(T("버전: ", "Version: ") + image.Version);
            return string.Join(Environment.NewLine, lines.ToArray());
        }

        private void QueryWimImageIndexesAsync(string imagePath, Action<List<WimImageIndexInfo>, string> onComplete)
        {
            ThreadPool.QueueUserWorkItem(state => {
                List<WimImageIndexInfo> images = null;
                string loadError = null;
                try {
                    ProcessStartInfo psi = new ProcessStartInfo {
                        FileName = isWinPe ? Path.Combine(Environment.SystemDirectory, "dism.exe") : "dism.exe",
                        Arguments = "/Get-WimInfo /WimFile:" + QuoteCommandLineArgument(imagePath),
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.Default,
                        StandardErrorEncoding = Encoding.Default,
                        CreateNoWindow = true
                    };
                    string output;
                    string error;
                    int exitCode = RunProcessAndCapture(psi, out output, out error);
                    if (exitCode != 0) {
                        throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ?
                            T("DISM이 이미지 정보를 읽지 못했습니다.", "DISM could not read image information.") : error.Trim());
                    }
                    images = ParseWimImageIndexes(output);
                    if (images.Count == 0) {
                        throw new InvalidOperationException(T("이미지 인덱스가 없거나 DISM 출력에서 확인할 수 없습니다.", "No image indexes were found in the DISM output."));
                    }
                } catch (Exception ex) {
                    loadError = ex.Message;
                }

                SafeUiInvoke(() => {
                    if (onComplete != null) onComplete(images, loadError);
                });
            });
        }

        private void StartCapture(object sender, EventArgs e)
        {
            if (isTaskRunning) {
                MessageBox.Show("이미 다른 작업이 진행 중입니다. 완료 또는 중지 후 다시 시도하세요.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string capDir = txtCapSrc.Text;
            string outWim = txtCapOut.Text;
            string[] captureMetadata;
            try {
                captureMetadata = NormalizeCaptureMetadata(txtCapName.Text, txtCapDescription.Text);
            } catch (ArgumentException ex) {
                MessageBox.Show(T("이미지 이름/설명을 확인하세요: ", "Check the image name/description: ") + ex.Message,
                    T("잘못된 이미지 메타데이터", "Invalid image metadata"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string imgName = captureMetadata[0];
            string imgDescription = captureMetadata[1];
            string comp = (cmbCapCompress.SelectedIndex == 0) ? "max" : (cmbCapCompress.SelectedIndex == 1 ? "fast" : "none");
            bool isAppend = (chkCapAppend != null && chkCapAppend.Checked);
            bool useWimlib = cmbCapEngine.SelectedIndex == 1;
            bool deploymentCapture = cmbCapPurpose.SelectedIndex == 0;
            bool integrityEnabled = chkCapIntegrity.Checked;
            bool verifyEnabled = chkCapVerify.Checked;
            string wimlibExe = useWimlib ? GetWimlibExecutablePath() : null;

            if (!Directory.Exists(capDir)) {
                MessageBox.Show("캡처할 원본 폴더를 찾을 수 없습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (string.IsNullOrEmpty(outWim)) {
                MessageBox.Show("생성될 WIM 파일 경로를 지정해 주세요.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            try {
                capDir = Path.GetFullPath(capDir);
                outWim = Path.GetFullPath(outWim);
            } catch (Exception ex) {
                MessageBox.Show(T("캡처 경로가 올바르지 않습니다: ", "The capture path is invalid: ") + ex.Message,
                    T("오류", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (IsCaptureOutputInsideSource(capDir, outWim)) {
                MessageBox.Show(
                    T("출력 WIM 경로가 캡처 원본 폴더와 같거나 그 안에 있습니다.\n캡처 중 출력 파일이 원본에 포함되어 충돌할 수 있으므로 다른 위치를 선택하세요.",
                        "The output WIM is the capture source folder or is inside it.\nChoose another location to prevent the output from colliding with the captured source."),
                    T("경로 충돌", "Path conflict"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (Directory.Exists(outWim)) {
                MessageBox.Show(T("출력 WIM 경로가 폴더를 가리킵니다. 파일 경로를 선택하세요.", "The output WIM path points to a directory. Choose a file path."),
                    T("잘못된 출력 경로", "Invalid output path"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (useWimlib) {
                List<string> missingRuntimeFiles = GetMissingWimlibRuntimeFiles(AppDomain.CurrentDomain.BaseDirectory, IntPtr.Size == 8);
                if (missingRuntimeFiles.Count > 0) {
                    StringBuilder missingFileDetails = new StringBuilder();
                    foreach (string missingFile in missingRuntimeFiles) {
                        if (missingFileDetails.Length > 0) missingFileDetails.AppendLine();
                        missingFileDetails.Append(missingFile);
                    }
                    MessageBox.Show(
                        T("선택한 wimlib 캡처 엔진의 필수 파일을 찾을 수 없습니다.\n앱과 함께 배포된 wimlib 폴더에서 현재 앱 아키텍처의 실행 파일과 DLL을 확인하세요.\n",
                            "Required files for the selected wimlib capture engine are missing.\nCheck that the wimlib executable and DLL for this app's architecture are beside the app.\n") + missingFileDetails,
                        T("wimlib 엔진 누락", "Missing wimlib engine"),
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                    return;
                }
            }
            bool outputExisted = File.Exists(outWim);
            long originalOutputLength = 0;
            DateTime originalOutputLastWriteUtc = DateTime.MinValue;
            if (isAppend) {
                if (!File.Exists(outWim)) {
                    MessageBox.Show("추가 캡처(/Append-Image) 대상 WIM 파일이 존재하지 않습니다.\n기존 .wim 파일을 선택하거나 '기존 WIM에 추가' 체크를 해제하세요.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            } else if (File.Exists(outWim)) {
                if (MessageBox.Show("대상 WIM 파일이 이미 존재합니다. 덮어쓰시겠습니까?", "덮어쓰기 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                try {
                    FileInfo existingOutput = new FileInfo(outWim);
                    originalOutputLength = existingOutput.Length;
                    originalOutputLastWriteUtc = existingOutput.LastWriteTimeUtc;
                } catch (Exception ex) {
                    MessageBox.Show(T("기존 출력 이미지의 상태를 확인할 수 없습니다: ", "Could not inspect the existing output image: ") + ex.Message,
                        T("오류", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }
            if (deploymentCapture) {
                DeploymentAuditResult audit;
                try {
                    audit = InspectDeploymentSourceReadOnly(capDir);
                } catch (Exception ex) {
                    MessageBox.Show(T("배포 이미지 사전 검사를 완료할 수 없어 캡처를 중단했습니다. 원본 폴더 권한과 상태를 확인하세요.\n",
                        "Could not complete the deployment-image preflight, so capture was stopped. Check source permissions and availability.\n") +
                        SanitizePersistentText(ex.Message),
                        T("배포 사전 검사 실패", "Deployment preflight failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                string deploymentPrompt = BuildCapturePurposeGuidance(true) + "\n\n" +
                    FormatDeploymentAudit(audit) +
                    T("\n\n이 절차는 안내와 읽기 전용 검사입니다. 앱은 Sysprep·재부팅·정리 작업을 실행하지 않습니다. 결과를 검토하고 현재 캡처를 계속하려면 [예]를 누르세요.",
                        "\n\nThis is guidance plus a read-only scan. The app does not run Sysprep, reboot, or clean personal data. Review the results and choose [Yes] to continue.");
                if (MessageBox.Show(deploymentPrompt, T("배포용 캡처 전 안전 검사", "Deployment capture safety check"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            }
            if (IsCaptureSourceOnActiveWindowsVolume(capDir, Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                Environment.SystemDirectory)) {
                string activeWindowsPrompt = T(
                    "현재 실행 중인 Windows 볼륨에서 캡처하려고 합니다.\n일부 파일은 사용 중이거나 캡처 중 변경될 수 있으며, 실행 중인 OS의 백업/복구 가능성을 보장하지 않습니다.\n이 원본을 계속 캡처하시겠습니까?",
                    "You are about to capture the currently running Windows volume.\nSome files may be in use or change during capture; this does not guarantee a consistent backup or recoverability of the running OS.\nContinue with this source?");
                if (MessageBox.Show(activeWindowsPrompt, T("현재 Windows 볼륨 확인", "Confirm live Windows source"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            }
            if (isWinPe) {
                if (isArm64 && useWimlib) {
                    MessageBox.Show(T("ARM64 WinPE에는 wimlib 바이너리가 없습니다. DISM을 직접 선택해야 합니다.",
                        "No wimlib binary is packaged for ARM64 WinPE. Select DISM explicitly."),
                        T("지원하지 않는 엔진", "Unsupported engine"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                if (!useWimlib && !File.Exists(Path.Combine(Environment.SystemDirectory, "dism.exe"))) {
                    MessageBox.Show(T("WinPE에서 DISM 실행 파일을 찾지 못했습니다. 아무 캡처도 시작하지 않았습니다.",
                        "DISM was not found in WinPE. Capture was not started."),
                        T("DISM 누락", "DISM missing"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                SetWinPeRecoveryLogDestination("capture", capDir, outWim, useWimlib ? "wimlib" : "DISM");
                if (!ConfirmWinPeCapturePreflight(capDir, outWim, isAppend, comp)) return;
            }
            if (!ConfirmDestinationPreflight(T("WIM 폴더 캡처", "Capture folder to WIM"),
                capDir, outWim, false, 0,
                T("캡처 결과 Index는 생성 후 조회", "Capture result Index is queried after creation"),
                T("펌웨어/파티션 변경 없음", "No firmware/partition changes"))) return;

            string captureOutputPath = outWim;
            if (!isAppend) {
                try {
                    captureOutputPath = CreateTemporaryCapturePath(outWim);
                } catch (Exception ex) {
                    MessageBox.Show(T("임시 출력 경로를 준비할 수 없습니다: ", "Could not prepare a temporary output path: ") + ex.Message,
                        T("오류", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }

            string extraFlags = "";
            string cfgPath = null;
            try {
                if (chkCapWimScript != null && chkCapWimScript.Checked) {
                    cfgPath = EnsureWimScriptFile(Path.GetTempPath());
                    if (!useWimlib) extraFlags += string.Format(" /ConfigFile:\"{0}\"", cfgPath);
                }
            } catch (Exception ex) {
                MessageBox.Show(T("캡처 제외 설정을 준비할 수 없습니다: ", "Could not prepare capture exclusions: ") + ex.Message,
                    T("오류", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (!useWimlib) {
                if (integrityEnabled) extraFlags += " /CheckIntegrity";
                if (verifyEnabled) extraFlags += " /Verify";
                if (!isAppend && chkCapBootable != null && chkCapBootable.Checked) extraFlags += " /Bootable";
            }

            bool automaticThreads = cmbCapThreadMode.SelectedIndex == 0;
            int actualCaptureThreads = ResolveCaptureThreadCount(
                captureProcessorCountError == null ? captureProcessorCount : 0,
                (int)numCapThreads.Value, automaticThreads);
            string args = useWimlib
                ? BuildWimlibCaptureArguments(capDir, isAppend ? outWim : captureOutputPath,
                    imgName, imgDescription, comp, isAppend, cfgPath, actualCaptureThreads,
                    chkCapIntegrity.Checked, chkCapBootable.Checked)
                : BuildDismCaptureArguments(capDir, outWim, captureOutputPath, imgName,
                    imgDescription, comp, isAppend, extraFlags);

            txtCapLog.AppendText("===========================================\r\n");
            txtCapLog.AppendText(string.Format("캡처 엔진: {0}{1}\r\n",
                useWimlib ? "wimlib-imagex 1.14.5" : "DISM",
                useWimlib ? string.Format(" (스레드 모드: {0}, 감지 CPU: {1}, 실제 적용: {2})",
                    automaticThreads ? "자동" : "수동",
                    captureProcessorCountError == null ? captureProcessorCount.ToString(CultureInfo.InvariantCulture) : "감지 실패",
                    actualCaptureThreads) : " (앱에서 스레드 수를 설정하지 않음)"));
            if (useWimlib && automaticThreads && captureProcessorCountError != null) {
                txtCapLog.AppendText(T("CPU 수 감지 실패로 안전한 1 스레드 기본값을 적용합니다: ",
                    "CPU count detection failed; using the safe 1-thread fallback: ") + captureProcessorCountError + "\r\n");
            }
            txtCapLog.AppendText(T("캡처 목적: ", "Capture purpose: ") + (deploymentCapture ? T("배포용", "Deployment") : T("백업용", "Backup")) + "\r\n");
            txtCapLog.AppendText(T("새 Index 메타데이터: ", "New index metadata: ") +
                T("이름=", "Name=") + imgName + T(" / 설명=", " / Description=") +
                (string.IsNullOrEmpty(imgDescription) ? T("(비어 있음)", "(empty)") : imgDescription) + "\r\n");
            txtCapLog.AppendText((isAppend ? "기존 WIM에 이미지 추가 캡처" : "폴더 WIM 캡처") + " 시작...\r\n");
            txtCapLog.AppendText("원본 폴더: " + capDir + "\r\n대상 WIM: " + outWim + "\r\n");
            if (!isAppend) txtCapLog.AppendText(T("임시 캡처 경로: ", "Temporary capture path: ") + captureOutputPath + "\r\n");
            LogToFile((isAppend ? "추가 캡처 시작: " : "폴더 캡처 시작: ") + capDir + " -> " + outWim);

            string trackedCaptureOperationId = null;
            Action<TimeSpan> onCaptureSuccess = elapsed => {
                if (!isAppend) {
                    try {
                        CommitTemporaryCapture(captureOutputPath, outWim, outputExisted,
                            originalOutputLength, originalOutputLastWriteUtc);
                    } catch (Exception ex) {
                        CompleteTrackedOperation(trackedCaptureOperationId, "failed", elapsed,
                            "Capture process completed but safe output replacement failed: " + ex.Message, null);
                        txtCapLog.AppendText(T("오류: 캡처는 완료했지만 최종 이미지 교체에 실패했습니다: ", "Error: capture completed, but committing the final image failed: ") + ex.Message + "\r\n");
                        LogToFile("WIM 캡처 결과 교체 실패: " + outWim + " (" + ex.Message + ")");
                        string cleanupError = null;
                        try {
                            DeleteTemporaryCapture(captureOutputPath);
                        } catch (Exception cleanupException) {
                            cleanupError = T("\n임시 이미지 정리도 실패했습니다: ", "\nTemporary image cleanup also failed: ") + cleanupException.Message;
                        }
                        MessageBox.Show(
                            T("캡처 프로세스는 성공했지만 결과 파일을 안전하게 교체하지 못했습니다. 기존 파일을 삭제하는 방식으로 재시도하지 않았습니다.\n임시 이미지: ",
                                "The capture process succeeded, but the result could not be safely committed. No delete-and-retry was attempted.\nTemporary image: ") +
                                captureOutputPath + cleanupError,
                            T("이미지 교체 실패", "Image commit failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                        HandleCompletionActions();
                        return;
                    }
                }
                txtCapLog.AppendText(T("생성된 WIM Index의 실제 이름/설명을 조회 중...\r\n",
                    "Querying the actual name/description of the created WIM index...\r\n"));
                QueryWimImageIndexesAsync(outWim, (images, queryError) => {
                    if (!string.IsNullOrEmpty(queryError)) {
                        string lookupFailure = T("캡처는 성공했지만 결과 Index 메타데이터 조회에 실패했습니다: ",
                            "Capture succeeded, but querying the result index metadata failed: ") + queryError;
                        txtCapLog.AppendText("경고: " + lookupFailure + "\r\n");
                        LogToFile(lookupFailure + " (" + outWim + ")");
                        string lookupHistoryError = AppendTrackedOperationResult(trackedCaptureOperationId,
                            "Index metadata lookup failed: " + queryError);
                        if (!string.IsNullOrEmpty(lookupHistoryError))
                            txtCapLog.AppendText(T("작업 기록에 조회 실패를 저장하지 못했습니다: ", "Could not save lookup failure to operation history: ") + lookupHistoryError + "\r\n");
                        return;
                    }
                    WimImageIndexInfo resultIndex = SelectCapturedImageIndexInfo(images, isAppend);
                    if (resultIndex == null) {
                        string noIndex = T("캡처는 성공했지만 예상한 결과 Index를 찾지 못했습니다.",
                            "Capture succeeded, but the expected result index was not found.");
                        txtCapLog.AppendText("경고: " + noIndex + "\r\n");
                        LogToFile(noIndex + " (" + outWim + ")");
                        string missingIndexHistoryError = AppendTrackedOperationResult(trackedCaptureOperationId,
                            "Capture succeeded; expected result index was not found.");
                        if (!string.IsNullOrEmpty(missingIndexHistoryError))
                            txtCapLog.AppendText(T("작업 기록 업데이트 실패: ", "Could not update operation history: ") + missingIndexHistoryError + "\r\n");
                        return;
                    }
                    string actualDescription = string.IsNullOrEmpty(resultIndex.Description)
                        ? T("(비어 있음)", "(empty)")
                        : resultIndex.Description;
                    string metadataResult = string.Format(CultureInfo.CurrentCulture,
                        T("실제 결과 Index: {0} / 이름: {1} / 설명: {2}",
                            "Actual result index: {0} / Name: {1} / Description: {2}"),
                        resultIndex.Index, resultIndex.Name, actualDescription);
                    txtCapLog.AppendText(metadataResult + "\r\n");
                    LogToFile(metadataResult + " (" + outWim + ")");
                    string metadataHistoryError = AppendTrackedOperationResult(trackedCaptureOperationId,
                        string.Format(CultureInfo.InvariantCulture, "Index {0}; Name: {1}; Description: {2}",
                            resultIndex.Index, resultIndex.Name, resultIndex.Description ?? ""));
                    if (!string.IsNullOrEmpty(metadataHistoryError))
                        txtCapLog.AppendText(T("실제 Index 메타데이터를 작업 기록에 저장하지 못했습니다: ",
                            "Could not save actual index metadata to operation history: ") + metadataHistoryError + "\r\n");
                });
                double outMB = File.Exists(outWim) ? (double)new FileInfo(outWim).Length / (1024 * 1024) : 0;
                txtCapLog.AppendText(string.Format("성공: WIM 캡처 완료! (소요: {0}, 크기: {1:N1} MB)\r\n", FormatElapsed(elapsed), outMB));
                LogToFile("WIM 캡처 성공: " + outWim);
                string integrityStatus = integrityEnabled ? T("사용", "enabled") :
                    T("사용 안 함 (다음 캡처에서 무결성 옵션 선택)", "not enabled (select the integrity option next time)");
                string verifyStatus = verifyEnabled ? T("완료", "completed") :
                    T("실행 안 됨 (다음 캡처에서 캡처 후 검증 선택)", "not run (select Capture verification next time)");
                string indexSummary = isAppend
                    ? T("실제 WIM 목록에서 추가된 Index 이름/설명을 조회합니다.",
                        "The appended index name/description is queried from the resulting WIM.")
                    : T("새 WIM의 Index 이름/설명을 실제 결과에서 조회합니다.",
                        "The new WIM index name/description is queried from the actual output.");
                if (isWinPe) {
                    MessageBox.Show(this,
                        string.Format(T("WIM 캡처가 완료되었습니다.\n소요 시간: {0}\n대상 파일: {1} ({2:N1} MB)\n{3}\n캡처 로그에서 실제 Index 이름/설명 조회 결과를 확인하세요.",
                                "WIM capture completed.\nElapsed: {0}\nFile: {1} ({2:N1} MB)\n{3}\nCheck the capture log for the actual index name/description query result."),
                            FormatElapsed(elapsed), outWim, outMB, indexSummary),
                        T("WinPE 캡처 완료", "WinPE capture complete"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    HandleCompletionActions();
                    return;
                }
                DialogResult viewInfo = MessageBox.Show(
                    string.Format(T("WIM 캡처가 완료되었습니다!\n소요 시간: {0}\n대상 파일: {1} ({2:N1} MB)\n무결성 검사 옵션: {3}\n캡처 검증: {4}\n{5}\n\nIndex/에디션 정보도 확인하시겠습니까?", "WIM capture completed!\nElapsed: {0}\nFile: {1} ({2:N1} MB)\nIntegrity option: {3}\nCapture verification: {4}\n{5}\n\nWould you like to inspect the WIM indexes/editions now?"),
                        FormatElapsed(elapsed), outWim, outMB, integrityStatus, verifyStatus, indexSummary),
                    T("캡처 완료 및 후속 확인", "Capture complete and review"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                string outDir = Path.GetDirectoryName(outWim);
                if (chkOpenFolder.Checked && Directory.Exists(outDir)) {
                    Process.Start("explorer.exe", outDir);
                }
                if (viewInfo == DialogResult.Yes) {
                    txtFile.Text = outWim;
                    tabControl.SelectedTab = tabSplit;
                    highlightLatestCaptureIndexInInfo = true;
                    BtnWimInfo_Click(btnInfo, EventArgs.Empty);
                }
                HandleCompletionActions();
            };
            Action onCaptureFailure = isAppend ? null : (Action)(() => DeleteTemporaryCapture(captureOutputPath));
            string taskTitle = isAppend ? "WIM 추가 캡처" : "폴더 WIM 캡처";
            OperationRecord trackedCaptureOperation = BeginTrackedOperation("capture", capDir, outWim, "", useWimlib ? "wimlib" : "DISM");
            if (trackedCaptureOperation == null) return;
            trackedCaptureOperationId = trackedCaptureOperation.Id;
            if (useWimlib) {
                List<string> commands = new List<string> { args };
                if (verifyEnabled) commands.Add("verify " + QuoteCommandLineArgument(captureOutputPath));
                RunProcessSequenceAsync(wimlibExe, commands, "wimlib-imagex", txtCapLog, prgCap, lblCapProgress, btnStopCap, taskTitle, onCaptureSuccess, onCaptureFailure);
            } else {
                RunDismAsync(args, txtCapLog, prgCap, lblCapProgress, btnStopCap, taskTitle, onCaptureSuccess, onCaptureFailure);
            }
        }

        private void BtnApplyImg_Click(object sender, EventArgs e)
        {
            if (isTaskRunning) { MessageBox.Show("이미 다른 작업이 진행 중입니다.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            bool returningFromPartitionInit = openingApplyFromPartitionInitReturn && partitionInitReturnAvailable;
            ApplyReturnState returnState = returningFromPartitionInit ? pendingApplyReturn : null;
            string queuedSource = resumedApplySource;
            string queuedTarget = resumedApplyTarget;
            string queuedIndex = resumedApplyIndex;
            string queuedOptions = resumedApplyOptions;
            resumedApplySource = null;
            resumedApplyTarget = null;
            resumedApplyIndex = null;
            resumedApplyOptions = null;
            if (returningFromPartitionInit) {
                queuedSource = null;
                queuedTarget = null;
                queuedIndex = null;
                queuedOptions = null;
            }

            Rectangle applyWorkingArea = Screen.FromControl(this).WorkingArea;
            int applyWidth = Math.Min(920, Math.Max(700, applyWorkingArea.Width - 40));
            int applyHeight = Math.Min(820, Math.Max(480, applyWorkingArea.Height - 40));
            Form applyForm = new Form {
                Text = T("WIM/ESD 이미지 적용 (/Apply-Image & 부트 구성)", "Apply WIM/ESD Image (/Apply-Image & Boot)"),
                Size = new Size(applyWidth, applyHeight),
                StartPosition = FormStartPosition.CenterParent,
                MinimumSize = new Size(Math.Min(700, applyWidth), Math.Min(480, applyHeight)),
                AutoScaleMode = AutoScaleMode.Dpi,
                FormBorderStyle = FormBorderStyle.Sizable,
                MaximizeBox = true,
                MinimizeBox = false
            };
            string initialApplySource = returningFromPartitionInit
                ? (returnState != null && IsApplyReturnSourceUnchanged(returnState, returnState.SourcePath)
                    ? returnState.SourcePath : "")
                : (!string.IsNullOrEmpty(queuedSource) ? queuedSource : (File.Exists(txtCapOut.Text) ? txtCapOut.Text : ""));
            Panel applyOptions = new Panel { Size = new Size(900, 720), Dock = DockStyle.Fill, AutoScroll = true };
            applyOptions.HorizontalScroll.Enabled = false;
            applyOptions.HorizontalScroll.Visible = false;
            applyOptions.AutoScrollMinSize = new Size(1, 720);
            Panel applyActions = new Panel { Dock = DockStyle.Bottom, Height = 82, Padding = new Padding(12, 4, 12, 6) };

            Label l1 = new Label { Location = new Point(15, 18), Size = new Size(95, 22), Text = T("원본 WIM/ESD:", "Source:") };
            TextBox tSrc = new TextBox { Location = new Point(115, 16), Size = new Size(620, 23), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Text = initialApplySource };
            Button bSrc = new Button { Location = new Point(745, 14), Size = new Size(76, 26), Anchor = AnchorStyles.Top | AnchorStyles.Right, Text = T("찾아보기", "Browse") };
            bSrc.Click += (s2, e2) => {
                OpenFileDialog d = new OpenFileDialog { Filter = "WIM/ESD 파일 (*.wim;*.esd)|*.wim;*.esd|모든 파일 (*.*)|*.*" };
                if (d.ShowDialog() == DialogResult.OK) tSrc.Text = d.FileName;
            };

            Label l2 = new Label { Location = new Point(15, 54), Size = new Size(120, 22), Text = T("Windows 대상 파티션:", "Windows target:") };
            ComboBox cmbApplyPartition = new ComboBox { Location = new Point(140, 52), Size = new Size(595, 23), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, DropDownStyle = ComboBoxStyle.DropDownList, Enabled = false, DropDownWidth = Math.Min(820, Math.Max(300, applyWidth - 190)) };
            Button bReloadPartitions = new Button { Location = new Point(745, 50), Size = new Size(76, 26), Anchor = AnchorStyles.Top | AnchorStyles.Right, Text = T("재조회", "Reload") };
            Label lApplyPath = new Label { Location = new Point(15, 88), Size = new Size(120, 22), Text = T("적용 경로:", "Apply path:") };
            TextBox tDir = new TextBox { Location = new Point(140, 86), Size = new Size(595, 23), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Text = queuedTarget ?? "", ReadOnly = true };
            Button bDir = new Button { Location = new Point(745, 84), Size = new Size(76, 26), Anchor = AnchorStyles.Top | AnchorStyles.Right, Text = T("폴더...", "Folder...") };
            Label lblPartitionStatus = new Label {
                Location = new Point(140, 112), Size = new Size(681, 28), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true, BorderStyle = BorderStyle.FixedSingle, ForeColor = Color.DimGray,
                Text = T("로컬 파티션 목록을 조회 중입니다.", "Loading local partition list.")
            };
            CheckBox cFormatApplyTarget = new CheckBox {
                Location = new Point(15, 145), Size = new Size(790, 26), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Text = T("선택한 Windows 대상 파티션을 포맷한 뒤 적용 (기존 데이터 전체 삭제)", "Format the selected Windows target before apply (ERASE ALL DATA)"),
                Checked = false
            };
            Label lApplyFormatFileSystem = new Label {
                Location = new Point(15, 176), Size = new Size(90, 22), Text = T("파일시스템:", "File system:")
            };
            ComboBox cmbApplyFormatFileSystem = new ComboBox {
                Location = new Point(105, 173), Size = new Size(145, 24), DropDownStyle = ComboBoxStyle.DropDownList,
                Enabled = false
            };
            cmbApplyFormatFileSystem.Items.Add(T("파일시스템 선택...", "Select file system..."));
            cmbApplyFormatFileSystem.Items.Add("NTFS");
            cmbApplyFormatFileSystem.SelectedIndex = 0;
            Label lblApplyFormatNotice = new Label {
                Location = new Point(260, 173), Size = new Size(561, 34), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = false, AutoSize = false, ForeColor = Color.DarkOrange,
                Text = T("별도 부팅 대상은 포맷하지 않습니다. EFI/System/MBR Active 또는 종류가 불명확한 파티션은 차단됩니다.",
                    "The separate boot target is never formatted. EFI/System/MBR Active or unrecognized partitions are blocked.")
            };
            ToolTip partitionToolTip = new ToolTip();
            List<DiskPartitionInfo> applyPartitionOptions = new List<DiskPartitionInfo>();
            List<DiskPartitionInfo> bootPartitionOptions = new List<DiskPartitionInfo>();
            DiskPartitionInfo selectedApplyPartition = null;
            DiskPartitionInfo selectedBootPartition = null;
            string selectedBootText = null;
            string queuedBootTarget = null;
            bool partitionSelectionReady = false;
            bool applySelectionStale = false;
            bool bootSelectionStale = false;
            bool updatingPartitionControls = false;
            int partitionLoadVersion = 0;

            Label lBootDrv = new Label { Location = new Point(15, 148), Size = new Size(120, 22), Text = T("부팅 대상 (별도):", "Boot target (separate):") };
            ComboBox cmbBootPartition = new ComboBox { Location = new Point(140, 215), Size = new Size(681, 23), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, DropDownStyle = ComboBoxStyle.DropDownList, Enabled = false, DropDownWidth = Math.Min(820, Math.Max(300, applyWidth - 190)) };
            Label lblPartitionLegend = new Label {
                Location = new Point(140, 176), Size = new Size(681, 28), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = false, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.DimGray,
                Text = T("파랑: UEFI ESP  |  주황: BIOS/MBR Active  |  회색: 일반/비호환",
                    "Blue: UEFI ESP  |  Orange: BIOS/MBR Active  |  Gray: General/incompatible")
            };
            Label lblBootTargetSummary = new Label {
                Location = new Point(140, 208), Size = new Size(681, 40), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = false, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.DimGray,
                Text = T("Windows 적용 대상과 별도입니다. 자동 매칭 또는 명시적인 부팅 파티션을 선택하세요.",
                    "Separate from the Windows target. Use auto-match or explicitly choose a boot partition.")
            };

            Label l3 = new Label { Location = new Point(15, 431), Size = new Size(95, 22), Text = T("이미지 Index:", "Image Index:") };
            ComboBox cmbImageIndex = new ComboBox { Location = new Point(115, 429), Size = new Size(620, 23), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, DropDownStyle = ComboBoxStyle.DropDownList, Enabled = false };
            Button bReloadImages = new Button { Location = new Point(745, 428), Size = new Size(76, 25), Anchor = AnchorStyles.Top | AnchorStyles.Right, Text = T("재조회", "Reload") };
            Label lblImageIndexStatus = new Label { Location = new Point(115, 454), Size = new Size(706, 22), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, AutoEllipsis = false, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.DimGray };
            Label lblImageDetails = new Label {
                Location = new Point(115, 479), Size = new Size(706, 78), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = false, BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(5),
                Text = T("이미지를 선택하면 Windows 이미지 정보가 표시됩니다.", "Select an image to view its Windows image information.")
            };
            ToolTip imageDetailsToolTip = new ToolTip();
            CheckBox cInt = new CheckBox { Location = new Point(15, 569), Size = new Size(155, 22), Text = "CheckIntegrity", Checked = true };
            CheckBox cVer = new CheckBox { Location = new Point(180, 569), Size = new Size(100, 22), Text = "Verify", Checked = false };
            CheckBox cCompact = new CheckBox { Location = new Point(290, 569), Size = new Size(120, 22), Text = "/Compact", Checked = false };

            string appUnattend = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "autounattend.xml");
            CheckBox cApplyUnattend = new CheckBox {
                Location = new Point(15, 604),
                Size = new Size(790, 23),
                Text = T("적용 완료 후 autounattend.xml 바로 적용 (Windows\\Panther\\unattend.xml)", "Apply autounattend.xml after image apply (Windows\\Panther\\unattend.xml)"),
                Checked = false
            };

            Button bUnattend = new Button { Location = new Point(15, 632), Size = new Size(790, 36), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Text = T("autounattend.xml 생성 및 편집기 열기...", "Open autounattend.xml Generator & Editor...") };
            bUnattend.Click += (s2, e2) => {
                string targetBase = Directory.Exists(tDir.Text) ? tDir.Text : txtOut.Text;
                ShowAutounattendGenerator(targetBase);
            };

            CheckBox cRunBcdboot = new CheckBox {
                Location = new Point(15, 252),
                Size = new Size(790, 22),
                Text = T("적용 후 bcdboot 부팅 구성 자동 실행", "Run bcdboot automatically after apply"),
                Checked = true
            };
            CheckBox cAutoBoot = new CheckBox {
                Location = new Point(15, 279),
                Size = new Size(790, 22),
                Text = T("같은 디스크의 부트 파티션 자동 매칭", "Auto-match boot partition on same disk"),
                Checked = !returningFromPartitionInit,
                Enabled = !returningFromPartitionInit
            };
            if (returningFromPartitionInit)
                cAutoBoot.Text = T("복귀 후 명시적 부팅 파티션 선택 필요", "Choose an explicit boot partition after returning");

            Label lBootMode = new Label { Location = new Point(15, 311), Size = new Size(75, 22), Text = T("부트 방식:", "Boot Mode:") };
            ComboBox cmbBootMode = new ComboBox { Location = new Point(92, 309), Size = new Size(190, 23), DropDownStyle = ComboBoxStyle.DropDownList };
            cmbBootMode.Items.AddRange(new object[] {
                T("자동 (기본)", "Auto (Default)"),
                "UEFI (/f UEFI)",
                "BIOS (/f BIOS)",
                "ALL (/f ALL)"
            });
            cmbBootMode.SelectedIndex = 0;

            Dictionary<string, string> queuedApplyValues = ParseOperationOptions(returningFromPartitionInit ? null : queuedOptions);
            string queuedValue;
            int queuedNumber;
            if (queuedApplyValues.TryGetValue("integrity", out queuedValue)) cInt.Checked = queuedValue == "1";
            if (queuedApplyValues.TryGetValue("verify", out queuedValue)) cVer.Checked = queuedValue == "1";
            if (queuedApplyValues.TryGetValue("compact", out queuedValue)) cCompact.Checked = queuedValue == "1";
            if (queuedApplyValues.TryGetValue("formatTarget", out queuedValue)) cFormatApplyTarget.Checked = queuedValue == "1";
            if (queuedApplyValues.TryGetValue("formatFileSystem", out queuedValue) &&
                int.TryParse(queuedValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out queuedNumber) &&
                queuedNumber >= 0 && queuedNumber < cmbApplyFormatFileSystem.Items.Count) {
                cmbApplyFormatFileSystem.SelectedIndex = queuedNumber;
            }
            if (queuedApplyValues.TryGetValue("applyUnattend", out queuedValue)) cApplyUnattend.Checked = queuedValue == "1";
            if (queuedApplyValues.TryGetValue("runBcdboot", out queuedValue)) cRunBcdboot.Checked = queuedValue == "1";
            if (queuedApplyValues.TryGetValue("autoBoot", out queuedValue)) cAutoBoot.Checked = queuedValue == "1";
            if (queuedApplyValues.TryGetValue("bootMode", out queuedValue) && int.TryParse(queuedValue, out queuedNumber)) {
                cmbBootMode.SelectedIndex = Math.Max(0, Math.Min(cmbBootMode.Items.Count - 1, queuedNumber));
            }
            if (!returningFromPartitionInit && queuedApplyValues.TryGetValue("bootTarget", out queuedValue)) queuedBootTarget = queuedValue;

            Label lBootNotice = new Label {
                Location = new Point(15, 342),
                Size = new Size(790, 42),
                AutoEllipsis = false,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.DarkOrange,
                Text = T("부팅 파일 대상은 포맷하지 않지만 기존 부팅 구성을 갱신할 수 있습니다.", "The boot target is not formatted, but its existing boot configuration may be updated.")
            };
            Button bDiskPrep = new Button { Location = new Point(15, 390), Size = new Size(790, 36), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right, Text = T("디스크 파티션 초기화 도우미 (UEFI/GPT · BIOS/MBR)...", "Disk Partition Helper (UEFI/GPT · BIOS/MBR)...") };
            bool partitionInitHandoffRequested = false;

            Button bRun = new Button { Dock = DockStyle.Top, Height = 36, Text = T("이미지 적용 시작 (/Apply-Image)", "Start Apply Image (/Apply-Image)"), BackColor = Color.LightSkyBlue, Enabled = false };
            Button bQueueApply = new Button { Dock = DockStyle.Bottom, Height = 30, Text = T("적용 작업을 대기열에 추가 (실행 안 함)", "Queue apply task (does not execute)") };
            int imageLoadVersion = 0;
            bool imageSelectionReady = false;
            string loadedImagePath = null;
            long loadedImageLength = 0;
            DateTime loadedImageLastWriteUtc = DateTime.MinValue;
            int imageDetailsRequestVersion = 0;
            System.Windows.Forms.Timer imageLoadTimer = new System.Windows.Forms.Timer { Interval = 450 };
            ToolTip imageStatusToolTip = new ToolTip();
            List<DiskPartitionInfo> loadedPartitions = null;
            bDiskPrep.Click += (s2, e2) => {
                if (!CanStartPartitionInitializationHandoff(partitionInitHandoffRequested, applyForm.IsDisposed)) return;
                pendingApplyReturn = CreateApplyReturnState(tSrc.Text, loadedImagePath, loadedImageLength,
                    loadedImageLastWriteUtc, imageSelectionReady,
                    cmbImageIndex.SelectedItem as WimImageIndexInfo);
                partitionInitReturnAvailable = true;
                partitionInitHandoffRequested = true;
                applyForm.Close();
            };
            Action refreshApplyRunEnabled = delegate {
                string currentPath = null;
                string validatedIndex;
                WimImageIndexInfo selected = cmbImageIndex.SelectedItem as WimImageIndexInfo;
                try { currentPath = Path.GetFullPath(tSrc.Text.Trim()); } catch { }
                bool imageReady = TryGetValidatedImageIndex(imageSelectionReady, loadedImagePath, currentPath, selected, false, out validatedIndex);
                bool bootTargetReady = !cRunBcdboot.Checked ||
                    (!bootSelectionStale && (cAutoBoot.Checked || selectedBootPartition != null));
                cFormatApplyTarget.Enabled = partitionSelectionReady && !applySelectionStale && selectedApplyPartition != null;
                cmbApplyFormatFileSystem.Enabled = cFormatApplyTarget.Enabled && cFormatApplyTarget.Checked;
                string formatError = cFormatApplyTarget.Checked
                    ? GetApplyFormatTargetValidationError(selectedApplyPartition,
                        cRunBcdboot.Checked ? selectedBootPartition : null, tDir.Text, Environment.GetFolderPath(Environment.SpecialFolder.Windows))
                    : null;
                if (!string.IsNullOrEmpty(formatError)) {
                    lblApplyFormatNotice.Text = GetApplyFormatTargetValidationMessage(formatError);
                    lblApplyFormatNotice.ForeColor = Color.OrangeRed;
                } else {
                    lblApplyFormatNotice.Text = T("별도 부팅 대상은 포맷하지 않습니다. EFI/System/MBR Active 또는 종류가 불명확한 파티션은 차단됩니다.",
                        "The separate boot target is never formatted. EFI/System/MBR Active or unrecognized partitions are blocked.");
                    lblApplyFormatNotice.ForeColor = Color.DarkOrange;
                }
                bool formatTargetReady = !cFormatApplyTarget.Checked ||
                    (cmbApplyFormatFileSystem.SelectedIndex == 1 && string.IsNullOrEmpty(formatError));
                bRun.Enabled = partitionSelectionReady && !applySelectionStale &&
                    selectedApplyPartition != null && cmbApplyPartition.SelectedIndex >= 0 &&
                    bootTargetReady &&
                    formatTargetReady &&
                    !string.IsNullOrWhiteSpace(tDir.Text) && Directory.Exists(tDir.Text) && imageReady;
            };
            Action refreshBootTargetSummary = delegate {
                if (!partitionSelectionReady) {
                    lblBootTargetSummary.Text = T("시스템 파티션 목록을 사용할 수 없습니다. 재조회 후 다시 선택하세요.",
                        "System partition list is unavailable. Reload it, then choose a target.");
                    SetPartitionStatusAppearance(lblBootTargetSummary, true, loadedPartitions == null);
                } else if (bootSelectionStale) {
                    lblBootTargetSummary.Text = T("부팅 대상이 오래되었거나 목록에서 확인되지 않았습니다. 목록을 재조회한 뒤 다시 선택하세요.",
                        "The boot target is stale or missing from the inventory. Reload the list and choose it again.");
                    SetPartitionStatusAppearance(lblBootTargetSummary, true, true);
                } else if (selectedBootPartition != null) {
                    lblBootTargetSummary.Text = T("부팅 파일 대상: ", "Boot files target: ") + GetBootPartitionDisplay(selectedBootPartition);
                    SetPartitionStatusAppearance(lblBootTargetSummary, false, false);
                } else if (cAutoBoot.Checked) {
                    lblBootTargetSummary.Text = T("부팅 파일 대상: Windows 대상 디스크에서 안전하게 자동 매칭", "Boot files target: safely auto-match on the Windows target disk");
                    SetPartitionStatusAppearance(lblBootTargetSummary, false, false);
                } else {
                    lblBootTargetSummary.Text = T("부팅 파일 대상을 선택해야 합니다.", "Choose a boot files target.");
                    SetPartitionStatusAppearance(lblBootTargetSummary, cRunBcdboot.Checked, false);
                }
                cmbBootPartition.Enabled = partitionSelectionReady && cRunBcdboot.Checked;
                cAutoBoot.Enabled = cRunBcdboot.Checked && !returningFromPartitionInit;
                cmbBootMode.Enabled = cRunBcdboot.Checked;
                refreshApplyRunEnabled();
            };

            cmbApplyPartition.SelectedIndexChanged += (s2, e2) => {
                if (updatingPartitionControls) return;
                int selectedIndex = cmbApplyPartition.SelectedIndex;
                if (selectedIndex < 0 || selectedIndex >= applyPartitionOptions.Count) return;
                DiskPartitionInfo partition = applyPartitionOptions[selectedIndex];
                selectedApplyPartition = partition;
                applySelectionStale = false;
                cFormatApplyTarget.Checked = false;
                tDir.Text = GetApplyPartitionRoot(partition);
                lblPartitionStatus.Text = string.Format(T("Windows 대상 경로: {0} | {1}", "Windows target path: {0} | {1}"),
                    tDir.Text, GetApplyPartitionDisplay(partition));
                partitionToolTip.SetToolTip(lblPartitionStatus, lblPartitionStatus.Text);
                refreshApplyRunEnabled();
            };
            cmbBootPartition.SelectedIndexChanged += (s2, e2) => {
                if (updatingPartitionControls) return;
                int selectedIndex = cmbBootPartition.SelectedIndex;
                selectedBootPartition = selectedIndex >= 0 && selectedIndex < bootPartitionOptions.Count
                    ? bootPartitionOptions[selectedIndex] : null;
                selectedBootText = selectedBootPartition == null ? null : GetBootPartitionDisplay(selectedBootPartition);
                queuedBootTarget = null;
                bootSelectionStale = false;
                refreshBootTargetSummary();
                refreshApplyRunEnabled();
            };
            cRunBcdboot.CheckedChanged += (s2, e2) => refreshBootTargetSummary();
            cAutoBoot.CheckedChanged += (s2, e2) => refreshBootTargetSummary();
            cFormatApplyTarget.CheckedChanged += (s2, e2) => refreshApplyRunEnabled();
            cmbApplyFormatFileSystem.SelectedIndexChanged += (s2, e2) => refreshApplyRunEnabled();
            cmbBootMode.SelectedIndexChanged += (s2, e2) => cmbBootPartition.Invalidate();

            bDir.Click += (s2, e2) => {
                FolderBrowserDialog d = new FolderBrowserDialog {
                    Description = T("Windows 이미지 적용 경로를 선택하세요. 파티션 루트가 권장됩니다. 하위 폴더는 별도 위험 확인이 필요합니다.",
                        "Select the Windows image apply directory. A partition root is recommended; subfolders require a separate risk confirmation."),
                    ShowNewFolderButton = false
                };
                if (Directory.Exists(tDir.Text)) d.SelectedPath = tDir.Text;
                if (d.ShowDialog() != DialogResult.OK) return;
                string selectedPath;
                try { selectedPath = Path.GetFullPath(d.SelectedPath); }
                catch (Exception ex) {
                    MessageBox.Show(T("선택한 적용 경로를 확인할 수 없습니다: ", "Could not resolve the selected apply path: ") + ex.Message,
                        T("대상 경로 오류", "Invalid target path"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                DiskPartitionInfo mapped = partitionSelectionReady && loadedPartitions != null
                    ? FindPartitionForPath(loadedPartitions, selectedPath) : null;
                int optionIndex = FindPartitionOptionIndex(applyPartitionOptions, mapped);
                updatingPartitionControls = true;
                cmbApplyPartition.SelectedIndex = optionIndex;
                selectedApplyPartition = optionIndex >= 0 ? applyPartitionOptions[optionIndex] : null;
                cFormatApplyTarget.Checked = false;
                tDir.Text = selectedPath;
                applySelectionStale = false;
                updatingPartitionControls = false;
                lblPartitionStatus.Text = mapped == null
                    ? string.Format(T("선택 경로: {0} | 로컬 파티션으로 확인되지 않았습니다. 적용은 차단됩니다.", "Selected path: {0} | Not mapped to a local partition; apply will be blocked."), selectedPath)
                    : string.Format(T("사용자 지정 경로: {0} | {1}", "Custom path: {0} | {1}"), selectedPath, GetApplyPartitionDisplay(mapped));
                partitionToolTip.SetToolTip(lblPartitionStatus, lblPartitionStatus.Text);
                refreshApplyRunEnabled();
            };

            Action beginPartitionLoad = delegate {
                int requestVersion = ++partitionLoadVersion;
                string retainedTarget = tDir.Text.Trim();
                DiskPartitionInfo previousApplySelection = selectedApplyPartition;
                DiskPartitionInfo previousBootSelection = selectedBootPartition;
                bool previousApplySelectionStale = applySelectionStale;
                bool previousBootSelectionStale = bootSelectionStale;
                string previousBootTarget = previousBootSelection != null ? GetBootPartitionDisplay(previousBootSelection) : queuedBootTarget;
                partitionSelectionReady = false;
                applySelectionStale = previousApplySelection != null || previousApplySelectionStale;
                bootSelectionStale = previousBootSelection != null || previousBootSelectionStale || !string.IsNullOrWhiteSpace(previousBootTarget);
                selectedApplyPartition = null;
                selectedBootPartition = null;
                selectedBootText = null;
                applyPartitionOptions.Clear();
                bootPartitionOptions.Clear();
                updatingPartitionControls = true;
                cmbApplyPartition.Items.Clear();
                cmbApplyPartition.SelectedIndex = -1;
                cmbApplyPartition.Enabled = false;
                cmbBootPartition.Items.Clear();
                cmbBootPartition.SelectedIndex = -1;
                cmbBootPartition.Enabled = false;
                updatingPartitionControls = false;
                bReloadPartitions.Enabled = false;
                lblPartitionStatus.Text = T("로컬 파티션 목록 조회 중...", "Loading local partition list...");
                partitionToolTip.SetToolTip(lblPartitionStatus, lblPartitionStatus.Text);
                refreshApplyRunEnabled();

                ThreadPool.QueueUserWorkItem(state => {
                    List<DiskPartitionInfo> partitions = null;
                    string loadError = null;
                    try { partitions = GetDiskPartitions(); }
                    catch (Exception ex) { loadError = ex.Message; }
                    if (applyForm.IsDisposed || !applyForm.IsHandleCreated) return;
                    try {
                        applyForm.BeginInvoke((MethodInvoker)delegate {
                            if (applyForm.IsDisposed || requestVersion != partitionLoadVersion) return;
                            bReloadPartitions.Enabled = true;
                            if (loadError != null) {
                                loadedPartitions = null;
                                lblPartitionStatus.Text = T("파티션 목록 조회 실패: ", "Partition list query failed: ") + loadError +
                                    T(" 재조회를 누르세요.", " Use Reload to retry.");
                                SetPartitionStatusAppearance(lblPartitionStatus, true, true);
                                SetPartitionStatusAppearance(lblBootTargetSummary, true, true);
                                partitionToolTip.SetToolTip(lblPartitionStatus, lblPartitionStatus.Text);
                                refreshBootTargetSummary();
                                refreshApplyRunEnabled();
                                return;
                            }
                            loadedPartitions = partitions;
                            foreach (DiskPartitionInfo partition in partitions) {
                                if (!string.IsNullOrWhiteSpace(partition.DriveLetter)) {
                                    applyPartitionOptions.Add(partition);
                                    cmbApplyPartition.Items.Add(GetApplyPartitionDisplay(partition));
                                }
                            }
                            if (!returningFromPartitionInit) {
                                bootPartitionOptions.Add(null);
                                cmbBootPartition.Items.Add(T("자동 매칭 (Windows 대상 디스크)", "Auto-match (Windows target disk)"));
                            }
                            foreach (DiskPartitionInfo partition in partitions) {
                                bootPartitionOptions.Add(partition);
                                cmbBootPartition.Items.Add(GetBootPartitionDisplay(partition));
                            }
                            if (applyPartitionOptions.Count == 0) {
                                partitionSelectionReady = false;
                                lblPartitionStatus.Text = T("드라이브 문자가 있는 로컬 파티션이 없습니다. 파티션 정보를 다시 확인하세요.",
                                    "No local partition with a drive letter was found. Refresh the partition inventory.");
                                SetPartitionStatusAppearance(lblPartitionStatus, true, false);
                                SetPartitionStatusAppearance(lblBootTargetSummary, true, false);
                                partitionToolTip.SetToolTip(lblPartitionStatus, lblPartitionStatus.Text);
                                refreshBootTargetSummary();
                                refreshApplyRunEnabled();
                                return;
                            }
                            cmbApplyPartition.Enabled = true;
                            partitionSelectionReady = true;
                            DiskPartitionInfo mappedTarget = null;
                            if (!string.IsNullOrWhiteSpace(retainedTarget)) {
                                try { mappedTarget = FindPartitionForPath(partitions, Path.GetFullPath(retainedTarget)); }
                                catch { mappedTarget = null; }
                            }
                            if (previousApplySelection != null) {
                                DiskPartitionInfo refreshed = FindPartitionByNumber(partitions, previousApplySelection.DiskNumber, previousApplySelection.PartitionNumber);
                                if (AreSamePartitionSnapshot(previousApplySelection, refreshed)) {
                                    selectedApplyPartition = refreshed;
                                    applySelectionStale = false;
                                } else {
                                    applySelectionStale = true;
                                }
                            } else if (mappedTarget != null) {
                                selectedApplyPartition = mappedTarget;
                            }

                            if (string.IsNullOrWhiteSpace(retainedTarget) && !returningFromPartitionInit) {
                                selectedApplyPartition = FindDefaultApplyPartition(partitions, Environment.GetFolderPath(Environment.SpecialFolder.Windows));
                                retainedTarget = selectedApplyPartition == null ? "" : GetApplyPartitionRoot(selectedApplyPartition);
                                tDir.Text = retainedTarget;
                            }
                            int applyOptionIndex = FindPartitionOptionIndex(applyPartitionOptions, selectedApplyPartition);
                            updatingPartitionControls = true;
                            cmbApplyPartition.SelectedIndex = applyOptionIndex;
                            tDir.Text = retainedTarget;
                            int bootOptionIndex = returningFromPartitionInit ? -1 : 0;
                            bool staleBootRequest = previousBootSelectionStale;
                            DiskPartitionInfo requestedBootPartition = previousBootSelection == null ? null :
                                FindPartitionByNumber(partitions, previousBootSelection.DiskNumber, previousBootSelection.PartitionNumber);
                            if (previousBootSelection != null && !AreSamePartitionSnapshot(previousBootSelection, requestedBootPartition)) {
                                staleBootRequest = true;
                            } else if (requestedBootPartition == null && !string.IsNullOrWhiteSpace(previousBootTarget)) {
                                requestedBootPartition = FindQueuedBootPartition(partitions, previousBootTarget);
                            }
                            if (requestedBootPartition != null && !staleBootRequest) {
                                for (int i = bootPartitionOptions.Count > 0 && bootPartitionOptions[0] == null ? 1 : 0;
                                    i < bootPartitionOptions.Count; i++) {
                                    DiskPartitionInfo option = bootPartitionOptions[i];
                                    if (option.DiskNumber == requestedBootPartition.DiskNumber && option.PartitionNumber == requestedBootPartition.PartitionNumber) {
                                        bootOptionIndex = i;
                                        selectedBootPartition = option;
                                        selectedBootText = GetBootPartitionDisplay(option);
                                        queuedBootTarget = null;
                                        bootSelectionStale = false;
                                        break;
                                    }
                                }
                            } else if (previousBootSelection == null && !string.IsNullOrWhiteSpace(previousBootTarget)) {
                                staleBootRequest = true;
                            }
                            if (staleBootRequest) {
                                bootSelectionStale = true;
                                bootOptionIndex = -1;
                            } else if (previousBootSelection == null && string.IsNullOrWhiteSpace(previousBootTarget)) {
                                bootSelectionStale = false;
                            }
                            cmbBootPartition.SelectedIndex = bootOptionIndex;
                            if (!returningFromPartitionInit && bootOptionIndex == 0) {
                                selectedBootPartition = null;
                                selectedBootText = null;
                            }
                            updatingPartitionControls = false;

                            if (applySelectionStale) {
                                lblPartitionStatus.Text = T("선택한 Windows 파티션이 변경되었거나 사라졌습니다. 목록을 다시 확인하고 파티션을 재선택하세요.",
                                    "The selected Windows partition changed or disappeared. Review the refreshed list and select a partition again.");
                            } else if (!string.IsNullOrWhiteSpace(retainedTarget) && mappedTarget == null) {
                                lblPartitionStatus.Text = string.Format(T("저장된/사용자 지정 경로: {0} | 로컬 파티션 매핑이 확인되지 않았습니다.", "Saved/custom path: {0} | No local partition mapping was confirmed."), retainedTarget);
                            } else if (selectedApplyPartition != null) {
                                lblPartitionStatus.Text = string.Format(T("Windows 대상 경로: {0} | {1}", "Windows target path: {0} | {1}"),
                                    retainedTarget, GetApplyPartitionDisplay(selectedApplyPartition));
                            } else {
                                lblPartitionStatus.Text = T("Windows 대상 파티션을 선택하세요. NTFS 파티션 루트가 권장됩니다.",
                                    "Select a Windows target partition. An NTFS partition root is recommended.");
                            }
                            if (bootSelectionStale) {
                                lblPartitionStatus.Text += T(" 저장된 부팅 대상은 목록에서 확인되지 않았습니다. 다시 선택하세요.",
                                    " Saved boot target was not found; select it again.");
                            }
                            partitionToolTip.SetToolTip(lblPartitionStatus, lblPartitionStatus.Text);
                            refreshBootTargetSummary();
                            refreshApplyRunEnabled();
                        });
                    } catch (InvalidOperationException) {
                        // The dialog may close while the read-only inventory query is running.
                    }
                });
            };
            bReloadPartitions.Click += (s2, e2) => beginPartitionLoad();

            cmbImageIndex.SelectedIndexChanged += (s2, e2) => {
                string currentPath = null;
                try { currentPath = Path.GetFullPath(tSrc.Text.Trim()); } catch { }
                refreshApplyRunEnabled();
                WimImageIndexInfo selected = cmbImageIndex.SelectedItem as WimImageIndexInfo;
                int detailRequest = ++imageDetailsRequestVersion;
                if (selected == null || !imageSelectionReady || string.IsNullOrEmpty(loadedImagePath)) {
                    lblImageDetails.Text = T("이미지를 선택하면 Windows 이미지 정보가 표시됩니다.", "Select an image to view its Windows image information.");
                    imageDetailsToolTip.SetToolTip(lblImageDetails, lblImageDetails.Text);
                    return;
                }
                string detailsPath = loadedImagePath;
                string selectedSummary = FormatWimImageDetails(selected);
                lblImageDetails.Text = selectedSummary + Environment.NewLine +
                    T("Windows 버전/아키텍처 상세 정보를 조회 중...", "Loading Windows version/architecture details...");
                imageDetailsToolTip.SetToolTip(lblImageDetails, lblImageDetails.Text);
                ThreadPool.QueueUserWorkItem(state => {
                    WimImageIndexInfo detail = null;
                    string detailError = null;
                    try { detail = QueryWimImageDetails(detailsPath, selected); }
                    catch (Exception ex) { detailError = ex.Message; }
                    if (applyForm.IsDisposed || !applyForm.IsHandleCreated) return;
                    try {
                        applyForm.BeginInvoke((MethodInvoker)delegate {
                            WimImageIndexInfo current = cmbImageIndex.SelectedItem as WimImageIndexInfo;
                            string completionPath = null;
                            try { completionPath = Path.GetFullPath(tSrc.Text.Trim()); } catch { }
                            if (applyForm.IsDisposed || detailRequest != imageDetailsRequestVersion ||
                                current == null || current.Index != selected.Index ||
                                !string.Equals(detailsPath, completionPath, StringComparison.OrdinalIgnoreCase)) return;
                            string detailText = detail == null ? selectedSummary : FormatWimImageDetails(detail);
                            if (!string.IsNullOrWhiteSpace(detailError))
                                detailText += Environment.NewLine + T("상세 정보 조회 실패: ", "Details unavailable: ") + detailError;
                            lblImageDetails.Text = detailText;
                            imageDetailsToolTip.SetToolTip(lblImageDetails, detailText);
                        });
                    } catch (InvalidOperationException) {
                        // The dialog may close while DISM is still running.
                    }
                });
            };
            Action beginImageIndexLoad = null;
            Action scheduleImageIndexLoad = null;
            beginImageIndexLoad = () => {
                imageLoadTimer.Stop();
                int requestVersion = ++imageLoadVersion;
                imageSelectionReady = false;
                loadedImagePath = null;
                loadedImageLength = 0;
                loadedImageLastWriteUtc = DateTime.MinValue;
                cmbImageIndex.Items.Clear();
                cmbImageIndex.Enabled = false;
                bRun.Enabled = false;
                imageDetailsRequestVersion++;
                lblImageDetails.Text = T("먼저 이미지를 조회한 뒤 Index를 선택하세요.", "Load the image list, then select an Index.");
                string requestedPath = tSrc.Text.Trim();
                string requestedText = requestedPath;
                if (!File.Exists(requestedPath)) {
                    lblImageIndexStatus.Text = T("먼저 유효한 WIM/ESD 파일을 선택하세요.", "Select a valid WIM/ESD file first.");
                    imageStatusToolTip.SetToolTip(lblImageIndexStatus, lblImageIndexStatus.Text);
                    return;
                }
                try {
                    requestedPath = Path.GetFullPath(requestedPath);
                } catch (Exception ex) {
                    lblImageIndexStatus.Text = T("이미지 경로가 올바르지 않습니다: ", "Invalid image path: ") + ex.Message;
                    imageStatusToolTip.SetToolTip(lblImageIndexStatus, lblImageIndexStatus.Text);
                    return;
                }
                long requestedLength;
                DateTime requestedLastWriteUtc;
                try {
                    FileInfo sourceInfo = new FileInfo(requestedPath);
                    if (!sourceInfo.Exists) throw new FileNotFoundException("The selected image no longer exists.", requestedPath);
                    requestedLength = sourceInfo.Length;
                    requestedLastWriteUtc = sourceInfo.LastWriteTimeUtc;
                } catch (Exception ex) {
                    lblImageIndexStatus.Text = T("이미지 파일 정보를 읽을 수 없습니다: ", "Could not read image file metadata: ") + ex.Message;
                    imageStatusToolTip.SetToolTip(lblImageIndexStatus, lblImageIndexStatus.Text);
                    return;
                }
                lblImageIndexStatus.Text = T("이미지 인덱스 조회 중...", "Loading image indexes...");
                imageStatusToolTip.SetToolTip(lblImageIndexStatus, lblImageIndexStatus.Text);
                ThreadPool.QueueUserWorkItem(state => {
                    List<WimImageIndexInfo> images = null;
                    string loadError = null;
                    try {
                        ProcessStartInfo psi = new ProcessStartInfo {
                            FileName = "dism.exe",
                            Arguments = "/Get-WimInfo /WimFile:" + QuoteCommandLineArgument(requestedPath),
                            UseShellExecute = false,
                            RedirectStandardOutput = true,
                            RedirectStandardError = true,
                            StandardOutputEncoding = Encoding.Default,
                            StandardErrorEncoding = Encoding.Default,
                            CreateNoWindow = true
                        };
                        string output;
                        string error;
                        int exitCode = RunProcessAndCapture(psi, out output, out error);
                        if (exitCode != 0) {
                            throw new InvalidOperationException(BuildWimInfoFailure(exitCode, output, error));
                        }
                        images = ParseWimImageIndexes(output);
                        if (images.Count == 0) {
                            throw new InvalidOperationException(T("이미지 인덱스가 없거나 DISM 출력에서 확인할 수 없습니다.", "No image indexes were found in the DISM output."));
                        }
                        FileInfo currentSource = new FileInfo(requestedPath);
                        if (!currentSource.Exists || currentSource.Length != requestedLength ||
                            currentSource.LastWriteTimeUtc != requestedLastWriteUtc) {
                            throw new InvalidOperationException(T("Index 조회 중 원본 이미지가 변경되어 목록을 사용할 수 없습니다.",
                                "The source image changed while indexes were loading; the list cannot be used."));
                        }
                    } catch (Exception ex) {
                        loadError = ex.Message;
                    }

                    if (applyForm.IsDisposed || !applyForm.IsHandleCreated) return;
                    try {
                        applyForm.BeginInvoke((MethodInvoker)delegate {
                            if (applyForm.IsDisposed || requestVersion != imageLoadVersion ||
                                !string.Equals(requestedText, tSrc.Text.Trim(), StringComparison.OrdinalIgnoreCase)) return;
                            if (loadError != null) {
                                lblImageIndexStatus.Text = T("목록 조회 실패: ", "Index load failed: ") + loadError;
                                imageStatusToolTip.SetToolTip(lblImageIndexStatus, lblImageIndexStatus.Text);
                                return;
                            }
                            cmbImageIndex.Items.Clear();
                            foreach (WimImageIndexInfo image in images) cmbImageIndex.Items.Add(image);
                            cmbImageIndex.SelectedIndex = -1;
                            cmbImageIndex.Enabled = true;
                            imageSelectionReady = true;
                            loadedImagePath = requestedPath;
                            loadedImageLength = requestedLength;
                            loadedImageLastWriteUtc = requestedLastWriteUtc;
                            bRun.Enabled = false;
                            int returnIndex = returningFromPartitionInit
                                ? FindRestorableApplyReturnIndex(returnState, requestedPath, images)
                                : -1;
                            if (returnIndex > 0) {
                                for (int i = 0; i < cmbImageIndex.Items.Count; i++) {
                                    WimImageIndexInfo candidate = cmbImageIndex.Items[i] as WimImageIndexInfo;
                                    if (candidate != null && candidate.Index == returnIndex) {
                                        cmbImageIndex.SelectedIndex = i;
                                        break;
                                    }
                                }
                            } else if (!returningFromPartitionInit && !string.IsNullOrEmpty(queuedIndex)) {
                                for (int i = 0; i < cmbImageIndex.Items.Count; i++) {
                                    WimImageIndexInfo candidate = cmbImageIndex.Items[i] as WimImageIndexInfo;
                                    if (candidate != null && candidate.Index.ToString(CultureInfo.InvariantCulture) == queuedIndex) {
                                        cmbImageIndex.SelectedIndex = i;
                                        break;
                                    }
                                }
                            }
                            lblImageIndexStatus.Text = string.Format(T("{0}개 이미지 인덱스를 확인했습니다.", "Loaded {0} image indexes."), images.Count);
                            if (returningFromPartitionInit && returnIndex <= 0) {
                                lblImageIndexStatus.Text += T(" 이전 Index를 안전하게 복원하지 못했습니다. Index를 직접 선택하세요.",
                                    " The previous Index could not be safely restored; select an Index manually.");
                            }
                            imageStatusToolTip.SetToolTip(lblImageIndexStatus, lblImageIndexStatus.Text);
                        });
                    } catch (InvalidOperationException) {
                        // The dialog may close while DISM is still running.
                    }
                });
            };
            scheduleImageIndexLoad = () => {
                imageLoadVersion++;
                imageSelectionReady = false;
                loadedImagePath = null;
                loadedImageLength = 0;
                loadedImageLastWriteUtc = DateTime.MinValue;
                imageDetailsRequestVersion++;
                cmbImageIndex.Items.Clear();
                cmbImageIndex.Enabled = false;
                bRun.Enabled = false;
                lblImageDetails.Text = T("이미지가 변경되었습니다. Index를 다시 조회하세요.", "Image changed; reload the index list.");
                imageLoadTimer.Stop();
                if (File.Exists(tSrc.Text.Trim())) {
                    lblImageIndexStatus.Text = T("이미지가 변경되었습니다. 목록 조회를 예약했습니다...", "Image changed; index loading is scheduled...");
                    imageLoadTimer.Start();
                } else {
                    lblImageIndexStatus.Text = T("먼저 유효한 WIM/ESD 파일을 선택하세요.", "Select a valid WIM/ESD file first.");
                }
                imageStatusToolTip.SetToolTip(lblImageIndexStatus, lblImageIndexStatus.Text);
            };
            imageLoadTimer.Tick += (s2, e2) => beginImageIndexLoad();
            tSrc.TextChanged += (s2, e2) => scheduleImageIndexLoad();
            bReloadImages.Click += (s2, e2) => beginImageIndexLoad();
            applyForm.Shown += (s2, e2) => {
                beginPartitionLoad();
                beginImageIndexLoad();
            };
            applyForm.FormClosed += (s2, e2) => {
                imageLoadTimer.Stop();
                imageLoadTimer.Dispose();
                imageStatusToolTip.Dispose();
                imageDetailsToolTip.Dispose();
                partitionToolTip.Dispose();
            };
            bRun.Click += (s2, e2) => {
                if (!File.Exists(tSrc.Text)) { MessageBox.Show("원본 이미지 파일을 찾을 수 없습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
                if (!Directory.Exists(tDir.Text)) { MessageBox.Show("적용 대상 폴더가 존재하지 않습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
                string currentImagePath;
                try {
                    currentImagePath = Path.GetFullPath(tSrc.Text.Trim());
                } catch (Exception ex) {
                    MessageBox.Show(T("원본 이미지 경로가 올바르지 않습니다: ", "The source image path is invalid: ") + ex.Message,
                        T("오류", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                WimImageIndexInfo selectedImage = cmbImageIndex.SelectedItem as WimImageIndexInfo;
                string idx;
                if (!TryGetValidatedImageIndex(imageSelectionReady, loadedImagePath, currentImagePath, selectedImage, false, out idx)) {
                    MessageBox.Show(T("현재 원본 이미지의 인덱스 목록을 확인한 뒤 유효한 이미지를 선택하세요.", "Load the current image's index list and select a valid image before applying."),
                        T("이미지 선택 필요", "Image selection required"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (cApplyUnattend.Checked && !File.Exists(appUnattend)) {
                    MessageBox.Show("앱 폴더에 autounattend.xml 파일이 없습니다.\n먼저 [autounattend.xml 생성 및 편집기 열기...]에서 생성해 주세요.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                string sourceImagePath = loadedImagePath;
                string flags = (cInt.Checked ? " /CheckIntegrity" : "") + (cVer.Checked ? " /Verify" : "") + (cCompact.Checked ? " /Compact" : "");
                string applyDir;
                try { applyDir = Path.GetFullPath(tDir.Text.Trim()); }
                catch (Exception ex) {
                    MessageBox.Show(T("적용 경로를 확인할 수 없습니다: ", "Could not resolve the apply path: ") + ex.Message,
                        T("대상 경로 오류", "Invalid target path"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                if (!partitionSelectionReady || loadedPartitions == null || applySelectionStale ||
                    selectedApplyPartition == null || cmbApplyPartition.SelectedIndex < 0) {
                    MessageBox.Show(T("현재 파티션 목록에서 Windows 대상 파티션을 선택한 뒤 적용하세요. 목록 조회 실패 또는 변경된 선택은 사용할 수 없습니다.",
                        "Select a Windows target partition from the current inventory. Failed queries or stale selections cannot be used."),
                        T("파티션 선택 필요", "Partition selection required"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                List<DiskPartitionInfo> partitions;
                DiskPartitionInfo osPartition;
                try {
                    partitions = GetDiskPartitions();
                    DiskPartitionInfo refreshedSelection = FindPartitionByNumber(partitions,
                        selectedApplyPartition.DiskNumber, selectedApplyPartition.PartitionNumber);
                    if (!AreSamePartitionSnapshot(selectedApplyPartition, refreshedSelection)) {
                        applySelectionStale = true;
                        refreshApplyRunEnabled();
                        MessageBox.Show(T("선택한 Windows 파티션이 조회 후 변경되었거나 사라졌습니다. 목록을 재조회하고 다시 선택하세요.",
                            "The selected Windows partition changed or disappeared after it was loaded. Reload the inventory and select it again."),
                            T("오래된 파티션 선택", "Stale partition selection"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    osPartition = FindPartitionForPath(partitions, applyDir);
                    if (osPartition == null) {
                        MessageBox.Show(string.Format(T("선택 경로를 로컬 파티션에 연결할 수 없습니다. 네트워크/비로컬 볼륨은 지원하지 않으며 자동으로 다른 경로로 바꾸지 않았습니다.\n경로: {0}",
                            "The selected path does not map to a local partition. Network/non-local volumes are unsupported; the path was not changed automatically.\nPath: {0}"), applyDir),
                            T("로컬 파티션 확인 실패", "Local partition not confirmed"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (osPartition.DiskNumber != refreshedSelection.DiskNumber ||
                        osPartition.PartitionNumber != refreshedSelection.PartitionNumber) {
                        MessageBox.Show(T("선택한 경로가 목록에서 선택한 Windows 파티션과 다릅니다. 경로를 자동 보정하지 않았습니다. 파티션을 다시 선택하세요.",
                            "The path resolves to a different partition than the selected Windows target. It was not corrected automatically; select the intended partition again."),
                            T("파티션 경로 불일치", "Partition/path mismatch"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    string currentWindowsDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                    bool currentWindowsVolume = IsCurrentWindowsVolumeTarget(applyDir, currentWindowsDirectory);
                    bool standardRoot = IsApplyTargetVolumeRoot(applyDir, osPartition);
                    if (!standardRoot || osPartition.IsSystemDisk || currentWindowsVolume) {
                        string confirmation = BuildApplyTargetConfirmation(applyDir, osPartition, currentWindowsDirectory);
                        if (MessageBox.Show(confirmation, T("Windows 대상 파티션 확인", "Confirm Windows target partition"),
                            MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                    }
                    if (!string.IsNullOrEmpty(currentWindowsDirectory) &&
                        AreDirectoriesOverlapping(applyDir, currentWindowsDirectory)) {
                        MessageBox.Show(string.Format(T("선택한 실제 경로가 현재 실행 중인 Windows 폴더와 겹쳐 적용을 차단했습니다.\n경로: {0}\n현재 Windows: {1}",
                            "The selected path overlaps the running Windows directory, so apply is blocked.\nPath: {0}\nRunning Windows: {1}"),
                            applyDir, currentWindowsDirectory),
                            T("활성 시스템 대상 차단", "Active system target blocked"),
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                } catch (Exception ex) {
                    MessageBox.Show(T("최신 파티션 정보를 확인할 수 없어 이미지 적용을 차단했습니다: ", "Could not verify the current partition inventory; image apply was blocked: ") + ex.Message,
                        T("파티션 사전 점검 실패", "Partition preflight failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                bool applyXml = cApplyUnattend.Checked;
                if (applyXml) {
                    string answerFileText;
                    try {
                        answerFileText = File.ReadAllText(appUnattend, Encoding.UTF8);
                    } catch (Exception ex) {
                        MessageBox.Show(T("autounattend.xml을 읽을 수 없습니다: ", "Could not read autounattend.xml: ") + ex.Message,
                            T("오류", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    if (GetLabConfigBypassKeys(answerFileText).Length > 0) {
                        string warning = T("LabConfig 하드웨어 우회 명령은 Windows 설치의 windowsPE 단계에서만 사용됩니다. DISM 이미지 적용 후 Windows\\Panther에 복사해도 우회는 실행되지 않으므로 이 경로에서는 해당 응답 파일을 복사하지 않습니다.\n\n응답 파일 없이 이미지 적용을 계속하시겠습니까? 우회를 사용하려면 Windows 설치 USB의 루트에 응답 파일을 배치하고 설치를 시작해야 합니다.",
                            "LabConfig hardware-bypass commands are for Windows Setup's windowsPE pass. Copying them to Windows\\Panther after DISM image apply will not run the bypass, so this path will not copy that answer file.\n\nContinue applying the image without the answer file? To use the optional bypass, place the answer file at the root of Windows installation media before starting Setup.");
                        if (MessageBox.Show(warning, T("LabConfig 적용 위치 확인", "LabConfig location warning"),
                            MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                        applyXml = false;
                    }
                }
                bool runBcd = cRunBcdboot.Checked;
                bool autoBoot = cAutoBoot.Checked;
                int bootModeIdx = cmbBootMode.SelectedIndex;
                string bootTargetText = selectedBootPartition != null
                    ? selectedBootText
                    : (queuedBootTarget ?? "");
                BootPartitionSelection bootSelection = null;
                if (runBcd) {
                    try {
                        if (selectedBootPartition != null) {
                            DiskPartitionInfo refreshedBoot = FindPartitionByNumber(partitions,
                                selectedBootPartition.DiskNumber, selectedBootPartition.PartitionNumber);
                            if (!AreSamePartitionSnapshot(selectedBootPartition, refreshedBoot)) {
                                MessageBox.Show(T("선택한 부팅 파티션이 조회 후 변경되었거나 사라졌습니다. 목록을 재조회하고 다시 선택하세요.",
                                    "The selected boot partition changed or disappeared after it was loaded. Reload the inventory and select it again."),
                                    T("오래된 부팅 파티션", "Stale boot partition"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                                return;
                            }
                        }
                        bootSelection = ResolveBootPartition(partitions, osPartition, bootModeIdx, autoBoot,
                            bootTargetText, selectedBootPartition, selectedBootText);
                    } catch (Exception ex) {
                        MessageBox.Show(T("디스크 파티션 정보를 읽을 수 없습니다: ", "Could not read disk partition information: ") + ex.Message,
                            T("오류", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    if (bootSelection == null) {
                        MessageBox.Show(T("안전하게 자동 매칭할 부트 파티션을 찾지 못했습니다. 별도 부팅 대상 목록에서 시스템 파티션을 직접 지정하거나 자동 bcdboot를 해제하세요. 기존 파티션은 변경하지 않았습니다.",
                            "No unambiguous boot partition was found. Choose the system partition from the separate boot-target list or disable automatic bcdboot. No partition was changed."),
                            T("부트 파티션 미확정", "Boot partition not resolved"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    string confirm = BuildBootPartitionConfirmation(applyDir, osPartition, bootSelection);
                    if (MessageBox.Show(confirm, T("부팅 파티션 확인", "Confirm boot partition"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                }
                string firmwareSummary = runBcd
                    ? string.Format(T("{0}; 부트 파일 구성 요청됨", "{0}; boot-file configuration requested"),
                        cmbBootMode.SelectedItem == null ? T("미확인 모드", "mode unavailable") : cmbBootMode.SelectedItem.ToString())
                    : T("bcdboot 해제; 부팅 구성 변경 없음", "bcdboot disabled; no boot configuration changes");
                if (isWinPe) {
                    SetWinPeRecoveryLogDestination("apply", sourceImagePath, applyDir, "DISM");
                    if (!ConfirmWinPeApplyPreflight(sourceImagePath, idx, selectedImage.Name, applyDir, osPartition)) return;
                }
                if (!ConfirmDestinationPreflight(T("WIM/ESD 이미지 적용", "Apply WIM/ESD image"),
                    sourceImagePath, applyDir, true, 0, selectedImage.ToString(), firmwareSummary)) return;
                try {
                    string[] existingEntries = Directory.GetFileSystemEntries(applyDir);
                    if (existingEntries.Length > 0) {
                        string warning = string.Format(T("적용 대상 폴더에 이미 {0}개 항목이 있습니다. 이미지 적용은 기존 파일을 덮어쓸 수 있습니다.\n대상: {1}\n\n중요한 데이터를 백업했으며 이 폴더를 대상으로 사용해야 하는지 확인했습니까?",
                            "The apply target already contains {0} item(s). Applying the image may overwrite existing files.\nTarget: {1}\n\nHave you backed up important data and confirmed this is the intended destination?"),
                            existingEntries.Length, applyDir);
                        if (MessageBox.Show(warning, T("기존 대상 데이터 확인", "Confirm existing target data"),
                            MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                    }
                } catch (Exception ex) {
                    MessageBox.Show(T("적용 대상 폴더 내용을 확인할 수 없습니다: ", "Could not inspect the apply target contents: ") + ex.Message,
                        T("사전 점검 실패", "Preflight failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                bool formatApplyTarget = cFormatApplyTarget.Checked;
                string formatFileSystem = null;
                if (formatApplyTarget) {
                    if (cmbApplyFormatFileSystem.SelectedIndex != 1) {
                        MessageBox.Show(T("포맷 파일시스템으로 NTFS를 명시적으로 선택하세요.", "Explicitly select NTFS as the format file system."),
                            T("파일시스템 선택 필요", "File system selection required"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    formatFileSystem = "NTFS";
                    string formatError = GetApplyFormatTargetValidationError(osPartition,
                        selectedBootPartition, applyDir, Environment.GetFolderPath(Environment.SpecialFolder.Windows));
                    if (!string.IsNullOrEmpty(formatError)) {
                        MessageBox.Show(GetApplyFormatTargetValidationMessage(formatError),
                            T("포맷 안전 점검 실패", "Format safety check failed"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }

                    try {
                        List<DiskPartitionInfo> latestPartitions = GetDiskPartitions();
                        DiskPartitionInfo latestTarget = FindPartitionByNumber(latestPartitions,
                            osPartition.DiskNumber, osPartition.PartitionNumber);
                        DiskPartitionInfo latestPathTarget = FindPartitionForPath(latestPartitions, applyDir);
                        if (!AreSamePartitionSnapshot(osPartition, latestTarget) ||
                            !AreSamePartitionSnapshot(osPartition, latestPathTarget)) {
                            MessageBox.Show(T("포맷 직전 Windows 대상 파티션이 변경되었거나 경로와 일치하지 않습니다. 포맷을 차단했습니다. 목록을 재조회하고 다시 확인하세요.",
                                "The Windows target changed or no longer matches the path immediately before formatting. Formatting was blocked; reload the inventory and confirm again."),
                                T("포맷 대상 변경", "Format target changed"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }

                        DiskPartitionInfo latestBootTarget = null;
                        if (selectedBootPartition != null) {
                            latestBootTarget = FindPartitionByNumber(latestPartitions,
                                selectedBootPartition.DiskNumber, selectedBootPartition.PartitionNumber);
                            if (!AreSamePartitionSnapshot(selectedBootPartition, latestBootTarget)) {
                                MessageBox.Show(T("별도 부팅 대상이 포맷 직전에 변경되었거나 사라졌습니다. Windows 파티션 포맷을 차단했습니다.",
                                    "The separate boot target changed or disappeared immediately before formatting. Windows target formatting was blocked."),
                                    T("부팅 대상 변경", "Boot target changed"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                                return;
                            }
                        }
                        if (runBcd) {
                            BootPartitionSelection latestBootSelection = ResolveBootPartition(latestPartitions, latestTarget,
                                bootModeIdx, autoBoot, bootTargetText, latestBootTarget, selectedBootText);
                            if (latestBootSelection == null || bootSelection == null ||
                                latestBootSelection.BootModeIndex != bootSelection.BootModeIndex ||
                                !AreSamePartitionSnapshot(bootSelection.Partition, latestBootSelection.Partition)) {
                                MessageBox.Show(T("부팅 파티션이 최종 확인 후 달라졌습니다. 포맷을 차단했습니다. 목록을 재조회하고 부팅 대상을 다시 확인하세요.",
                                    "The boot partition changed since its confirmation. Formatting was blocked; reload the inventory and reconfirm the boot target."),
                                    T("부팅 대상 재확인 필요", "Boot target reconfirmation required"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                                return;
                            }
                            bootSelection = latestBootSelection;
                        }
                        osPartition = latestTarget;
                        DiskPartitionInfo bootTargetForFormat = runBcd && bootSelection != null
                            ? bootSelection.Partition : latestBootTarget;
                        formatError = GetApplyFormatTargetValidationError(osPartition, bootTargetForFormat,
                            applyDir, Environment.GetFolderPath(Environment.SpecialFolder.Windows));
                        if (!string.IsNullOrEmpty(formatError)) {
                            MessageBox.Show(GetApplyFormatTargetValidationMessage(formatError),
                                T("포맷 안전 점검 실패", "Format safety check failed"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                    } catch (Exception ex) {
                        MessageBox.Show(T("포맷 직전 디스크/파티션 정보를 확인할 수 없어 포맷을 차단했습니다: ",
                            "Formatting was blocked because the disk/partition inventory could not be refreshed: ") + ex.Message,
                            T("포맷 사전 점검 실패", "Format preflight failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    BootPartitionSelection formatBootReference = bootSelection;
                    if (formatBootReference == null && selectedBootPartition != null) {
                        DiskPartitionInfo refreshedBoot = FindPartitionByNumber(partitions,
                            selectedBootPartition.DiskNumber, selectedBootPartition.PartitionNumber);
                        formatBootReference = new BootPartitionSelection { Partition = refreshedBoot, BootModeIndex = bootModeIdx };
                    }
                    string formatConfirmation = BuildApplyFormatConfirmation(applyDir, osPartition,
                        formatFileSystem, formatBootReference);
                    if (MessageBox.Show(formatConfirmation, T("Windows 대상 파티션 포맷 최종 확인", "Final confirmation: format Windows target"),
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                }
                string args = string.Format("/Apply-Image /ImageFile:\"{0}\" /Index:{1} /ApplyDir:\"{2}\"{3}", sourceImagePath, idx, applyDir, flags);
                Action<TimeSpan> onApplySuccess = delegate(TimeSpan elapsed) {
                    string unattendMsg = "";
                    if (applyXml && File.Exists(appUnattend)) {
                        try {
                            string pantherDir = Path.Combine(applyDir, "Windows\\Panther");
                            if (!Directory.Exists(pantherDir)) Directory.CreateDirectory(pantherDir);
                            string dstXml = Path.Combine(pantherDir, "unattend.xml");
                            File.Copy(appUnattend, dstXml, true);
                            unattendMsg = "\n• 무인 응답 파일 적용 완료: " + dstXml;
                            txtCapLog.AppendText("autounattend.xml 바로 적용 완료: " + dstXml + "\r\n");
                            LogToFile("무인 응답 파일 적용 완료: " + dstXml);
                        } catch (Exception exXml) {
                            txtCapLog.AppendText("autounattend.xml 적용 오류: " + exXml.Message + "\r\n");
                        }
                    }

                    if (runBcd) {
                        RunBcdbootAfterApply(applyDir, bootSelection, elapsed, unattendMsg);
                    } else {
                        txtCapLog.AppendText(string.Format("성공: 이미지 적용 완료! (소요: {0})\r\n", FormatElapsed(elapsed)));
                        txtCapLog.AppendText(BuildPostApplyBootGuidance(false, -1) + "\r\n");
                        LogToFile("이미지 적용 성공: " + applyDir);
                        MessageBox.Show(string.Format("이미지 적용이 완료되었습니다!\n소요 시간: {0}\n대상 폴더: {1}{2}\n\n{3}",
                            FormatElapsed(elapsed), applyDir, unattendMsg, BuildPostApplyBootGuidance(false, -1)),
                            "성공", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        HandleCompletionActions();
                    }
                };
                Func<int, string, string, string> applyFailureDetails = formatApplyTarget
                    ? (Func<int, string, string, string>)delegate(int exitCode, string error, string output) {
                        return string.Format(T(
                            "중요: Windows 대상 포맷은 성공하여 선택한 파티션의 기존 데이터가 이미 삭제되었습니다. DISM 이미지 적용도 실패했으므로 이미지가 완전히 적용되지 않았습니다. 대상: {0}\n복원하려면 백업이 필요합니다.",
                            "IMPORTANT: Formatting succeeded and the selected partition's previous data has already been erased. DISM image apply also failed, so the image is incomplete. Target: {0}\nA backup is required to restore the previous data."),
                            GetApplyPartitionDisplay(osPartition));
                    }
                    : null;
                Action applyFailure = formatApplyTarget
                    ? (Action)delegate {
                        if (isCancelRequested) {
                            SafeUiInvoke(() => MessageBox.Show(this, string.Format(T(
                                "이미지 적용이 중지되었습니다. 포맷은 이미 성공해 대상 파티션의 이전 데이터는 삭제된 상태입니다.\n대상: {0}\n필요하면 백업에서 복원하세요.",
                                "Image apply was canceled after formatting succeeded. The target partition's previous data remains erased.\nTarget: {0}\nRestore from a backup if needed."),
                                GetApplyPartitionDisplay(osPartition)),
                                T("포맷 후 적용 중지", "Apply canceled after format"), MessageBoxButtons.OK, MessageBoxIcon.Warning));
                        }
                    }
                    : null;

                if (formatApplyTarget) {
                    string formatScript;
                    try {
                        formatScript = BuildApplyFormatScript(osPartition);
                    } catch (Exception ex) {
                        MessageBox.Show(T("포맷 명령을 안전하게 준비하지 못해 아무 작업도 시작하지 않았습니다: ",
                            "Formatting was not started because a safe format command could not be prepared: ") + ex.Message,
                            T("포맷 준비 실패", "Format preparation failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    applyForm.Close();
                    txtCapLog.AppendText("===========================================\r\n");
                    txtCapLog.AppendText(T("Windows 대상 파티션 NTFS 포맷 및 이미지 적용을 시작합니다.\r\n",
                        "Starting Windows target NTFS format and image apply.\r\n"));
                    txtCapLog.AppendText(T("포맷 대상: ", "Format target: ") + GetApplyPartitionDisplay(osPartition) + "\r\n");
                    LogToFile("WIM apply format target: " + GetApplyPartitionDisplay(osPartition));
                    if (isWinPe) AppendWinPeRecoveryLog("FORMAT COMMAND SCRIPT:\r\n" + formatScript);
                    OperationRecord formatApplyOperation = BeginTrackedOperation("apply", sourceImagePath, applyDir, idx, "Format-Volume (NTFS) + DISM");
                    if (formatApplyOperation == null) return;
                    isCancelRequested = false;
                    SetTaskRunningState(true, btnStopCap);
                    StartAnimation(prgCap, lblCapProgress, T("Windows 대상 파티션 NTFS 포맷", "Formatting Windows target as NTFS"));
                    RunApplyFormatAsync(formatScript, (formatExitCode, formatError, formatOutput, formatElapsed, cancelled) => {
                        StopAnimation(prgCap, lblCapProgress);
                        SetTaskRunningState(false, null);
                        string expectedMarker = string.Format(CultureInfo.InvariantCulture,
                            "FORMAT_OK|Disk={0}|Partition={1}|Drive={2}:|FileSystem=NTFS",
                            osPartition.DiskNumber, osPartition.PartitionNumber, osPartition.DriveLetter);
                        bool formatSucceeded = !cancelled && formatExitCode == 0 &&
                            string.IsNullOrWhiteSpace(formatError) &&
                            formatOutput.IndexOf(expectedMarker, StringComparison.Ordinal) >= 0;
                        if (isWinPe) AppendWinPeRecoveryLog(string.Format(CultureInfo.InvariantCulture,
                            "FORMAT RESULT: {0}; ExitCode={1}; Elapsed={2}; Cancelled={3}; Error={4}; Output={5}",
                            formatSucceeded ? "succeeded" : "failed", formatExitCode,
                            FormatElapsed(formatElapsed), cancelled, formatError ?? "", formatOutput ?? ""));
                        if (!formatSucceeded) {
                            string warning = cancelled
                                ? string.Format(T("포맷이 중지되었습니다. 이미지 적용은 시작하지 않았습니다. 포맷이 부분적으로 진행되어 데이터가 손실되었을 수 있습니다.\n대상: {0}",
                                    "Formatting was canceled and image apply did not start. Formatting may have partially completed and data may be lost.\nTarget: {0}"),
                                    GetApplyPartitionDisplay(osPartition))
                                : string.Format(T("Windows 대상 포맷이 실패했거나 NTFS 완료를 확인할 수 없어 이미지 적용을 시작하지 않았습니다. 포맷 실패 중 일부 데이터가 삭제되었을 수 있습니다.\n대상: {0}\n오류: {1}\n출력: {2}",
                                    "Windows target formatting failed or NTFS completion could not be verified, so image apply was not started. A failed format may still have erased some data.\nTarget: {0}\nError: {1}\nOutput: {2}"),
                                    GetApplyPartitionDisplay(osPartition),
                                    string.IsNullOrWhiteSpace(formatError) ? formatExitCode.ToString(CultureInfo.InvariantCulture) : formatError,
                                    string.IsNullOrWhiteSpace(formatOutput) ? T("(출력 없음)", "(no output)") : formatOutput.Trim());
                            txtCapLog.AppendText("오류: " + warning + "\r\n");
                            LogToFile(warning);
                            CompleteTrackedOperation(formatApplyOperation.Id, cancelled ? "cancelled" : "failed",
                                formatElapsed, warning, null);
                            MessageBox.Show(this, warning, T("포맷 후 적용 중단", "Apply stopped after format failure"),
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return;
                        }
                        txtCapLog.AppendText(T("포맷 완료 및 NTFS 검증 성공. DISM 이미지 적용을 시작합니다.\r\n",
                            "Format completed and NTFS was verified. Starting DISM image apply.\r\n"));
                        RunDismAsync(args, txtCapLog, prgCap, lblCapProgress, btnStopCap,
                            "WIM 이미지 적용", onApplySuccess, applyFailure, applyFailureDetails);
                    });
                } else {
                    applyForm.Close();
                    txtCapLog.AppendText("===========================================\r\n");
                    txtCapLog.AppendText(string.Format("이미지 적용 시작: {0} (Index {1}: {2}) -> {3}\r\n", sourceImagePath, idx, selectedImage.Name, applyDir));
                    LogToFile("이미지 적용 시작: " + sourceImagePath + " (Index " + idx + ") -> " + applyDir);
                    if (BeginTrackedOperation("apply", sourceImagePath, applyDir, idx, "DISM") == null) return;
                    RunDismAsync(args, txtCapLog, prgCap, lblCapProgress, btnStopCap,
                        "WIM 이미지 적용", onApplySuccess);
                }
            };

            bQueueApply.Click += (s2, e2) => {
                string sourcePath = tSrc.Text.Trim();
                string targetPath = tDir.Text.Trim();
                WimImageIndexInfo image = cmbImageIndex.SelectedItem as WimImageIndexInfo;
                string commandIndex;
                if (string.IsNullOrWhiteSpace(sourcePath) || string.IsNullOrWhiteSpace(targetPath) ||
                    !TryGetValidatedImageIndex(imageSelectionReady, loadedImagePath, sourcePath, image, false, out commandIndex)) {
                    MessageBox.Show(T("유효한 원본/대상과 현재 원본에서 조회한 Index를 먼저 선택하세요.", "Set valid source/target paths and select an Index queried from the current source first."),
                        T("작업 정보 부족", "Missing operation details"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (cFormatApplyTarget.Checked) {
                    if (!partitionSelectionReady || applySelectionStale || selectedApplyPartition == null ||
                        cmbApplyFormatFileSystem.SelectedIndex != 1) {
                        MessageBox.Show(T("포맷 대기 작업에는 현재 목록에서 확인한 Windows 데이터 파티션과 NTFS 선택이 필요합니다.",
                            "A queued format requires a verified Windows data partition from the current inventory and an explicit NTFS selection."),
                            T("포맷 대상 확인 필요", "Format target required"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    string formatError = GetApplyFormatTargetValidationError(selectedApplyPartition,
                        cRunBcdboot.Checked ? selectedBootPartition : null, targetPath,
                        Environment.GetFolderPath(Environment.SpecialFolder.Windows));
                    if (!string.IsNullOrEmpty(formatError)) {
                        MessageBox.Show(GetApplyFormatTargetValidationMessage(formatError),
                            T("포맷 안전 점검 실패", "Format safety check failed"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }
                try {
                    OperationRecord queued = EnqueueOperation("apply", sourcePath, targetPath, commandIndex, "DISM",
                        BuildApplyQueueOptions(cInt, cVer, cCompact, cFormatApplyTarget, cmbApplyFormatFileSystem,
                            cApplyUnattend, cRunBcdboot, cAutoBoot, cmbBootMode,
                            selectedBootPartition != null ? GetBootPartitionQueueValue(selectedBootPartition) : queuedBootTarget));
                    MessageBox.Show(T("적용 작업 입력을 로컬 대기열에 저장했습니다. 자동 실행되지 않습니다.\n작업 ID: ",
                        "Apply inputs were saved to the local queue. The task will not run automatically.\nTask ID: ") + queued.Id.Substring(0, 8),
                        T("대기열 추가", "Queued"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                } catch (Exception ex) {
                    MessageBox.Show(T("적용 작업을 안전하게 저장하지 못했습니다: ", "Could not safely save the apply task: ") + SanitizePersistentText(ex.Message),
                        T("저장 실패", "Save failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };

            applyOptions.Controls.Add(l1); applyOptions.Controls.Add(tSrc); applyOptions.Controls.Add(bSrc);
            applyOptions.Controls.Add(l2); applyOptions.Controls.Add(cmbApplyPartition); applyOptions.Controls.Add(bReloadPartitions);
            applyOptions.Controls.Add(lApplyPath); applyOptions.Controls.Add(tDir); applyOptions.Controls.Add(bDir);
            applyOptions.Controls.Add(lblPartitionStatus);
            applyOptions.Controls.Add(cFormatApplyTarget); applyOptions.Controls.Add(lApplyFormatFileSystem);
            applyOptions.Controls.Add(cmbApplyFormatFileSystem); applyOptions.Controls.Add(lblApplyFormatNotice);
            applyOptions.Controls.Add(lBootDrv); applyOptions.Controls.Add(cmbBootPartition); applyOptions.Controls.Add(lblPartitionLegend); applyOptions.Controls.Add(lblBootTargetSummary);
            applyOptions.Controls.Add(cRunBcdboot); applyOptions.Controls.Add(cAutoBoot);
            applyOptions.Controls.Add(lBootMode); applyOptions.Controls.Add(cmbBootMode);
            applyOptions.Controls.Add(lBootNotice); applyOptions.Controls.Add(bDiskPrep);
            applyOptions.Controls.Add(l3); applyOptions.Controls.Add(cmbImageIndex); applyOptions.Controls.Add(bReloadImages);
            applyOptions.Controls.Add(lblImageIndexStatus); applyOptions.Controls.Add(lblImageDetails);
            applyOptions.Controls.Add(cInt); applyOptions.Controls.Add(cVer); applyOptions.Controls.Add(cCompact);
            applyOptions.Controls.Add(cApplyUnattend);
            applyOptions.Controls.Add(bUnattend);
            applyActions.Controls.Add(bRun);
            applyActions.Controls.Add(bQueueApply);
            applyForm.Controls.Add(applyOptions);
            applyForm.Controls.Add(applyActions);
            Action reflowApplyBootLayout = delegate {
                int panelWidth = Math.Max(620, applyOptions.ClientSize.Width);
                cmbApplyPartition.Size = new Size(Math.Max(300, panelWidth - 305), 28);
                cmbBootPartition.Size = new Size(Math.Max(300, panelWidth - 305), 28);
                cmbApplyPartition.ItemHeight = 28;
                cmbBootPartition.ItemHeight = 28;

                cFormatApplyTarget.Size = new Size(panelWidth - 30, 26);
                lApplyFormatFileSystem.Top = cFormatApplyTarget.Bottom + 4;
                cmbApplyFormatFileSystem.Top = lApplyFormatFileSystem.Top - 3;
                lblApplyFormatNotice.Top = cmbApplyFormatFileSystem.Top;
                lblApplyFormatNotice.Size = new Size(Math.Max(340, panelWidth - lblApplyFormatNotice.Left - 15), 34);
                lblApplyFormatNotice.Height = Math.Max(34, TextRenderer.MeasureText(lblApplyFormatNotice.Text, lblApplyFormatNotice.Font,
                    new Size(lblApplyFormatNotice.Width, 4096),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding).Height + 4);

                cmbBootPartition.Top = lblApplyFormatNotice.Bottom + 8;
                lBootDrv.Top = cmbBootPartition.Top + 3;
                lblPartitionLegend.Top = cmbBootPartition.Bottom + 6;
                lblPartitionLegend.Size = new Size(cmbBootPartition.Right - lblPartitionLegend.Left, 28);
                lblPartitionLegend.Height = Math.Max(28, TextRenderer.MeasureText(lblPartitionLegend.Text, lblPartitionLegend.Font,
                    new Size(lblPartitionLegend.Width, 4096),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding).Height + 4);

                lblBootTargetSummary.Top = lblPartitionLegend.Bottom + 4;
                lblBootTargetSummary.Size = new Size(cmbBootPartition.Right - lblBootTargetSummary.Left, 40);
                lblBootTargetSummary.Height = Math.Max(40, TextRenderer.MeasureText(lblBootTargetSummary.Text, lblBootTargetSummary.Font,
                    new Size(lblBootTargetSummary.Width, 4096),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding).Height + 4);

                cRunBcdboot.Top = lblBootTargetSummary.Bottom + 8;
                cAutoBoot.Top = cRunBcdboot.Bottom + 4;
                lBootMode.Top = cAutoBoot.Bottom + 6;
                cmbBootMode.Top = lBootMode.Top - 2;

                lBootNotice.Top = cmbBootMode.Bottom + 8;
                lBootNotice.Size = new Size(cmbBootPartition.Right - lBootNotice.Left, 42);
                lBootNotice.Height = Math.Max(42, TextRenderer.MeasureText(lBootNotice.Text, lBootNotice.Font,
                    new Size(lBootNotice.Width, 4096),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding).Height + 4);

                bDiskPrep.Top = lBootNotice.Bottom + 6;
                int desiredImageTop = bDiskPrep.Bottom + 12;
                int delta = desiredImageTop - l3.Top;
                if (delta != 0) {
                    l3.Top += delta;
                    cmbImageIndex.Top += delta;
                    bReloadImages.Top += delta;
                    lblImageIndexStatus.Top += delta;
                    lblImageDetails.Top += delta;
                    cInt.Top += delta;
                    cVer.Top += delta;
                    cCompact.Top += delta;
                    cApplyUnattend.Top += delta;
                    bUnattend.Top += delta;
                }
                applyOptions.AutoScrollMinSize = new Size(1, bUnattend.Bottom + 16);
            };
            applyForm.Resize += (s2, e2) => {
                int dropDownWidth = Math.Max(300, Math.Min(820, applyForm.ClientSize.Width - cmbApplyPartition.Left - 20));
                cmbApplyPartition.DropDownWidth = dropDownWidth;
                cmbBootPartition.DropDownWidth = dropDownWidth;
                reflowApplyBootLayout();
            };
            ApplyThemeToForm(applyForm);
            cmbApplyPartition.DrawMode = DrawMode.OwnerDrawFixed;
            cmbApplyPartition.ItemHeight = 28;
            cmbApplyPartition.Size = new Size(cmbApplyPartition.Width, 28);
            cmbApplyPartition.DrawItem += (s2, e2) => DrawPartitionListItem(e2, applyPartitionOptions, false, cmbBootMode.SelectedIndex);
            cmbBootPartition.DrawMode = DrawMode.OwnerDrawFixed;
            cmbBootPartition.ItemHeight = 28;
            cmbBootPartition.Size = new Size(cmbBootPartition.Width, 28);
            cmbBootPartition.DrawItem += (s2, e2) => DrawPartitionListItem(e2, bootPartitionOptions, true, cmbBootMode.SelectedIndex);
            reflowApplyBootLayout();
            applyForm.ShowDialog(this);
            if (partitionInitHandoffRequested) {
                tabControl.SelectedTab = tabPartitionInit;
                LayoutPartitionInitializationTab();
                RefreshPartitionInitializationInventory();
            }
        }

        private void DrawPartitionListItem(DrawItemEventArgs e, List<DiskPartitionInfo> options, bool bootList, int requestedBootMode)
        {
            if (e.Index < 0 || e.Index >= options.Count) return;
            DiskPartitionInfo partition = options[e.Index];
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            bool efiRole = partition != null && partition.IsEfiSystemPartition;
            bool mbrActiveRole = partition != null && partition.PartitionStyle == "MBR" && partition.IsActive;
            bool compatibleBootRole = !bootList || (partition != null &&
                (requestedBootMode == 0
                    ? ((efiRole && IsBootPartitionCompatible(partition, 1)) ||
                       (mbrActiveRole && IsBootPartitionCompatible(partition, 2)))
                    : IsBootPartitionCompatible(partition, requestedBootMode)));
            efiRole = efiRole && compatibleBootRole;
            mbrActiveRole = mbrActiveRole && compatibleBootRole;
            Color back;
            Color fore;
            Color accent;
            if (efiRole) {
                back = selected
                    ? (isDarkMode ? Color.FromArgb(30, 104, 164) : Color.FromArgb(150, 202, 244))
                    : (isDarkMode ? Color.FromArgb(35, 67, 94) : Color.FromArgb(222, 239, 253));
                fore = isDarkMode ? Color.White : Color.FromArgb(20, 54, 84);
                accent = isDarkMode ? Color.FromArgb(100, 180, 245) : Color.FromArgb(35, 112, 180);
            } else if (mbrActiveRole) {
                back = selected
                    ? (isDarkMode ? Color.FromArgb(163, 91, 24) : Color.FromArgb(255, 189, 112))
                    : (isDarkMode ? Color.FromArgb(91, 62, 35) : Color.FromArgb(255, 239, 219));
                fore = isDarkMode ? Color.White : Color.FromArgb(91, 48, 10);
                accent = isDarkMode ? Color.FromArgb(255, 178, 91) : Color.FromArgb(187, 99, 22);
            } else {
                back = selected
                    ? (isDarkMode ? Color.FromArgb(77, 83, 92) : Color.FromArgb(196, 211, 226))
                    : (isDarkMode ? darkCard : Color.FromArgb(232, 234, 237));
                fore = isDarkMode ? darkText : Color.FromArgb(35, 39, 43);
                accent = isDarkMode ? Color.FromArgb(170, 180, 192) : Color.FromArgb(112, 122, 132);
            }

            using (SolidBrush background = new SolidBrush(back)) e.Graphics.FillRectangle(background, e.Bounds);
            string text = partition == null
                ? (bootList ? T("자동 매칭 (Windows 대상 디스크)", "Auto-match (Windows target disk)") : "")
                : (bootList ? GetBootPartitionDisplay(partition) : GetApplyPartitionDisplay(partition));
            Rectangle textBounds = Rectangle.Inflate(e.Bounds, -7, 0);
            TextRenderer.DrawText(e.Graphics, text, e.Font, textBounds, fore,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (selected || (e.State & DrawItemState.Focus) == DrawItemState.Focus) {
                Rectangle border = e.Bounds;
                border.Width = Math.Max(1, border.Width - 1);
                border.Height = Math.Max(1, border.Height - 1);
                using (Pen outline = new Pen(accent, selected ? 2f : 1f)) e.Graphics.DrawRectangle(outline, border);
            }
            if ((e.State & DrawItemState.Focus) == DrawItemState.Focus) e.DrawFocusRectangle();
        }

        private void SetPartitionStatusAppearance(Label label, bool warning, bool error)
        {
            if (label == null) return;
            if (!warning) {
                label.BackColor = isDarkMode ? darkBg : lightBg;
                label.ForeColor = isDarkMode ? Color.Silver : Color.DimGray;
                return;
            }
            if (error) {
                label.BackColor = isDarkMode ? Color.FromArgb(82, 43, 43) : Color.FromArgb(253, 231, 230);
                label.ForeColor = isDarkMode ? Color.FromArgb(255, 220, 218) : Color.FromArgb(132, 32, 28);
            } else {
                label.BackColor = isDarkMode ? Color.FromArgb(78, 58, 34) : Color.FromArgb(255, 242, 214);
                label.ForeColor = isDarkMode ? Color.FromArgb(255, 224, 178) : Color.FromArgb(128, 69, 0);
            }
        }

        private List<DiskPartitionInfo> GetDiskPartitions()
        {
            string script =
                "$ErrorActionPreference = 'Stop'; " +
                "$disks = @{}; Get-Disk | ForEach-Object { $disks[[int]$_.Number] = $_ }; " +
                "$volumes = @{}; Get-Volume -ErrorAction SilentlyContinue | ForEach-Object { $v = $_; " +
                "if ($v.DriveLetter) { $volumes[[string]$v.DriveLetter] = $v }; " +
                "if ($v.UniqueId) { $volumes[[string]$v.UniqueId] = $v; $volumes[([string]$v.UniqueId).TrimEnd([char]92)] = $v }; " +
                "if ($v.Path) { $volumes[[string]$v.Path] = $v; $volumes[([string]$v.Path).TrimEnd([char]92)] = $v } }; " +
                "Get-Partition | ForEach-Object { " +
                "$p = $_; $d = $disks[[int]$p.DiskNumber]; if (-not $d) { throw ('Disk not found: ' + $p.DiskNumber) }; " +
                "$letter = if ($p.DriveLetter) { [string]$p.DriveLetter } else { '' }; " +
                "$v = if ($letter -and $volumes.ContainsKey($letter)) { $volumes[$letter] } else { $null }; " +
                "if (-not $v -and $p.AccessPaths) { foreach ($a in @($p.AccessPaths)) { $key = [string]$a; " +
                "if ($volumes.ContainsKey($key)) { $v = $volumes[$key]; break }; " +
                "$key = $key.TrimEnd([char]92); if ($volumes.ContainsKey($key)) { $v = $volumes[$key]; break } } }; " +
                "$gpt = if ($p.GptType) { [string]$p.GptType } else { '' }; " +
                "$mbr = if ($p.MbrType) { [string]$p.MbrType } else { '' }; " +
                "$active = if ($p.IsActive) { '1' } else { '0' }; " +
                "$size = [string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0}', [long]$p.Size); " +
                "$fs = if ($v) { [string]$v.FileSystem } else { '' }; " +
                "$label = if ($v -and $v.FileSystemLabel) { [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes([string]$v.FileSystemLabel)) } else { '' }; " +
                "$style = [string]$d.PartitionStyle; " +
                "$system = if ($d.IsSystem -or $d.IsBoot) { '1' } else { '0' }; " +
                "$access = if ($p.AccessPaths) { @($p.AccessPaths) -join ';' } else { '' }; " +
                "'{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}|{8}|{9}|{10}|{11}' -f " +
                "$p.DiskNumber, $p.PartitionNumber, $letter, $gpt, $mbr, $active, $size, $fs, $style, $system, $access, $label }";
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            ProcessStartInfo psi = new ProcessStartInfo {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + encoded,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.Default,
                StandardErrorEncoding = Encoding.Default,
                CreateNoWindow = true
            };

            string output;
            string error;
            int exitCode = RunProcessAndCapture(psi, out output, out error);
            if (exitCode != 0) {
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "PowerShell Get-Partition failed." : error.Trim());
            }

            return ParseDiskPartitionOutput(output);
        }

        private static List<DiskPartitionInfo> ParseDiskPartitionOutput(string output)
        {
            List<DiskPartitionInfo> partitions = new List<DiskPartitionInfo>();
            foreach (string line in (output ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) {
                string[] fields = line.Split('|');
                int diskNumber, partitionNumber;
                long sizeBytes;
                if (fields.Length != 12 ||
                    !int.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out diskNumber) ||
                    !int.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out partitionNumber) ||
                    !long.TryParse(fields[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out sizeBytes)) {
                    throw new InvalidOperationException("Unexpected Get-Partition output.");
                }
                string volumeLabel = "";
                if (!string.IsNullOrEmpty(fields[11])) {
                    try { volumeLabel = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(fields[11])); }
                    catch (Exception ex) { throw new InvalidOperationException("Invalid volume-label field in Get-Partition output.", ex); }
                }
                partitions.Add(new DiskPartitionInfo {
                    DiskNumber = diskNumber,
                    PartitionNumber = partitionNumber,
                    DriveLetter = fields[2].Trim().ToUpperInvariant(),
                    GptType = fields[3].Trim().Trim('{', '}'),
                    MbrType = fields[4].Trim(),
                    IsActive = fields[5] == "1",
                    SizeBytes = sizeBytes,
                    FileSystem = fields[7].Trim(),
                    VolumeLabel = volumeLabel,
                    PartitionStyle = fields[8].Trim().ToUpperInvariant(),
                    IsSystemDisk = fields[9] == "1",
                    AccessPaths = new List<string>(fields[10].Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                });
            }
            if (partitions.Count == 0) throw new InvalidOperationException("No partitions were returned by Get-Partition.");
            return partitions;
        }

        private static string GetApplyPartitionRoot(DiskPartitionInfo partition)
        {
            return partition == null || string.IsNullOrWhiteSpace(partition.DriveLetter)
                ? ""
                : partition.DriveLetter.Trim().TrimEnd(':', '\\', '/') + @":\";
        }

        private string GetApplyPartitionDisplay(DiskPartitionInfo partition)
        {
            string root = GetApplyPartitionRoot(partition);
            string label = string.IsNullOrWhiteSpace(partition.VolumeLabel)
                ? T("(레이블 없음)", "(no label)")
                : partition.VolumeLabel;
            string role = partition.IsEfiSystemPartition ? "UEFI ESP" :
                (partition.PartitionStyle == "MBR" && partition.IsActive ? "MBR Active" : partition.PartitionStyle);
            string systemDisk = partition.IsSystemDisk
                ? T(" / 시스템·부팅 디스크", " / system/boot disk") : "";
            string currentWindows = IsCurrentWindowsVolumeTarget(root, Environment.GetFolderPath(Environment.SpecialFolder.Windows))
                ? T(" / 현재 Windows 볼륨", " / running Windows volume") : "";
            return string.Format(T("{0} | 볼륨: {1} | 디스크 {2} 파티션 {3} | {4} | {5} | {6:N0} MB{7}{8}",
                "{0} | Volume: {1} | Disk {2} Partition {3} | {4} | {5} | {6:N0} MB{7}{8}"),
                root, label, partition.DiskNumber, partition.PartitionNumber,
                string.IsNullOrWhiteSpace(partition.FileSystem) ? T("파일시스템 미확인", "file system unknown") : partition.FileSystem,
                role, partition.SizeBytes / (1024.0 * 1024.0), systemDisk, currentWindows);
        }

        private int FindPartitionOptionIndex(List<DiskPartitionInfo> options, DiskPartitionInfo target)
        {
            if (options == null || target == null) return -1;
            for (int i = 0; i < options.Count; i++) {
                DiskPartitionInfo option = options[i];
                if (option != null && option.DiskNumber == target.DiskNumber &&
                    option.PartitionNumber == target.PartitionNumber) return i;
            }
            return -1;
        }

        private static bool AreSamePartitionSnapshot(DiskPartitionInfo expected, DiskPartitionInfo actual)
        {
            return expected != null && actual != null &&
                expected.DiskNumber == actual.DiskNumber &&
                expected.PartitionNumber == actual.PartitionNumber &&
                string.Equals(expected.DriveLetter, actual.DriveLetter, StringComparison.OrdinalIgnoreCase) &&
                expected.SizeBytes == actual.SizeBytes &&
                string.Equals(expected.FileSystem, actual.FileSystem, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(expected.VolumeLabel, actual.VolumeLabel, StringComparison.Ordinal) &&
                string.Equals(expected.PartitionStyle, actual.PartitionStyle, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(expected.GptType, actual.GptType, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(expected.MbrType, actual.MbrType, StringComparison.OrdinalIgnoreCase) &&
                expected.IsActive == actual.IsActive &&
                expected.IsSystemDisk == actual.IsSystemDisk;
        }

        private static DiskPartitionInfo FindDefaultApplyPartition(List<DiskPartitionInfo> partitions, string windowsDirectory)
        {
            string windowsRoot = string.IsNullOrWhiteSpace(windowsDirectory) ? "" : Path.GetPathRoot(windowsDirectory);
            List<DiskPartitionInfo> candidates = new List<DiskPartitionInfo>();
            foreach (DiskPartitionInfo partition in partitions) {
                if (string.IsNullOrWhiteSpace(partition.DriveLetter) ||
                    !string.Equals(partition.FileSystem, "NTFS", StringComparison.OrdinalIgnoreCase) ||
                    partition.IsEfiSystemPartition ||
                    (partition.PartitionStyle == "MBR" && partition.IsActive)) continue;
                string root = GetApplyPartitionRoot(partition);
                if (!string.IsNullOrEmpty(windowsRoot) &&
                    string.Equals(root, windowsRoot, StringComparison.OrdinalIgnoreCase)) continue;
                candidates.Add(partition);
            }
            candidates.Sort(delegate(DiskPartitionInfo left, DiskPartitionInfo right) {
                int systemDiskOrder = left.IsSystemDisk.CompareTo(right.IsSystemDisk);
                if (systemDiskOrder != 0) return systemDiskOrder;
                int diskOrder = left.DiskNumber.CompareTo(right.DiskNumber);
                return diskOrder != 0 ? diskOrder : left.PartitionNumber.CompareTo(right.PartitionNumber);
            });
            return candidates.Count == 0 ? null : candidates[0];
        }

        private static bool IsApplyTargetVolumeRoot(string applyPath, DiskPartitionInfo partition)
        {
            if (partition == null || string.IsNullOrWhiteSpace(partition.DriveLetter) || string.IsNullOrWhiteSpace(applyPath)) return false;
            string expectedRoot = partition.DriveLetter.Trim().TrimEnd(':', '\\', '/') + @":\";
            string actual = Path.GetFullPath(applyPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string expected = Path.GetFullPath(expectedRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsCurrentWindowsVolumeTarget(string applyPath, string windowsDirectory)
        {
            if (string.IsNullOrWhiteSpace(applyPath) || string.IsNullOrWhiteSpace(windowsDirectory)) return false;
            string targetRoot = Path.GetPathRoot(Path.GetFullPath(applyPath));
            string windowsRoot = Path.GetPathRoot(Path.GetFullPath(windowsDirectory));
            return !string.IsNullOrWhiteSpace(targetRoot) &&
                string.Equals(targetRoot, windowsRoot, StringComparison.OrdinalIgnoreCase);
        }

        private string BuildApplyTargetConfirmation(string applyPath, DiskPartitionInfo partition, string windowsDirectory)
        {
            StringBuilder details = new StringBuilder();
            details.AppendLine(T("실제 적용 경로: ", "Actual apply path: ") + applyPath);
            details.AppendLine(T("선택된 Windows 파티션: ", "Selected Windows partition: ") + GetApplyPartitionDisplay(partition));
            if (!IsApplyTargetVolumeRoot(applyPath, partition)) {
                details.AppendLine(T("위험: 파티션 루트가 아닌 사용자 지정 하위 경로입니다. 기존 파일을 덮어쓰거나 혼합된 Windows 디렉터리를 만들 수 있습니다.",
                    "Risk: this is a custom subdirectory, not the partition root. Existing files may be overwritten or the Windows directory may be mixed with other data."));
            }
            if (partition.IsSystemDisk) {
                details.AppendLine(T("위험: 현재 시스템/부팅 디스크에 있는 파티션입니다.", "Risk: this partition is on the current system/boot disk."));
            }
            if (IsCurrentWindowsVolumeTarget(applyPath, windowsDirectory)) {
                details.AppendLine(T("위험: 현재 실행 중인 Windows와 같은 볼륨입니다. Windows 폴더와 겹치는 경로는 별도 검사에서 차단됩니다.",
                    "Risk: this is the volume containing the running Windows installation. Paths overlapping its Windows directory are blocked separately."));
            }
            details.AppendLine(T("DISM은 대상 경로의 파일을 쓰거나 덮어쓸 수 있습니다. 파티션을 포맷하거나 초기화하지는 않지만, 경로와 백업 상태를 확인한 뒤 계속하세요.",
                "DISM may write or overwrite files at this target. It will not format or initialize the partition; verify the path and backups before continuing."));
            details.AppendLine(T("\n이 비표준/위험 대상 경로로 계속하시겠습니까?", "\nContinue with this nonstandard/risky target path?"));
            return details.ToString();
        }

        private static string GetApplyFormatTargetValidationError(DiskPartitionInfo partition, DiskPartitionInfo bootPartition,
            string applyPath, string windowsDirectory)
        {
            if (partition == null) return "missing-target";
            if (string.IsNullOrWhiteSpace(partition.DriveLetter) || partition.DriveLetter.Length != 1 ||
                !char.IsLetter(partition.DriveLetter[0])) return "missing-drive-letter";
            if (partition.SizeBytes <= 0) return "invalid-size";
            if (!IsApplyTargetVolumeRoot(applyPath, partition)) return "not-volume-root";
            if (partition.IsEfiSystemPartition) return "efi-system-partition";
            if (partition.PartitionStyle == "MBR" && partition.IsActive) return "active-mbr-partition";
            if (partition.IsSystemDisk) return "system-boot-disk";
            if (IsCurrentWindowsVolumeTarget(applyPath, windowsDirectory)) return "running-windows-volume";
            if (bootPartition != null && partition.DiskNumber == bootPartition.DiskNumber &&
                partition.PartitionNumber == bootPartition.PartitionNumber) return "boot-target";

            bool basicDataPartition = false;
            if (string.Equals(partition.PartitionStyle, "GPT", StringComparison.OrdinalIgnoreCase)) {
                basicDataPartition = string.Equals(partition.GptType, "ebd0a0a2-b9e5-4433-87c0-68b6b72699c7", StringComparison.OrdinalIgnoreCase);
            } else if (string.Equals(partition.PartitionStyle, "MBR", StringComparison.OrdinalIgnoreCase)) {
                string mbrType = (partition.MbrType ?? "").Trim();
                basicDataPartition = string.Equals(mbrType, "IFS", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(mbrType, "7", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(mbrType, "07", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(mbrType, "0x07", StringComparison.OrdinalIgnoreCase);
            }
            if (!basicDataPartition) return "not-basic-data-partition";
            if (!string.Equals(partition.FileSystem, "NTFS", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(partition.FileSystem, "FAT32", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(partition.FileSystem, "exFAT", StringComparison.OrdinalIgnoreCase)) return "unsupported-filesystem";
            return null;
        }

        private string GetApplyFormatTargetValidationMessage(string errorCode)
        {
            switch (errorCode) {
                case "missing-target":
                    return T("확인된 Windows 대상 파티션이 없어 포맷을 차단했습니다.", "Formatting is blocked because no verified Windows target partition is selected.");
                case "missing-drive-letter":
                    return T("드라이브 문자가 있는 로컬 볼륨만 포맷할 수 있습니다.", "Only a local volume with a drive letter can be formatted.");
                case "invalid-size":
                    return T("파티션 크기를 확인할 수 없어 포맷을 차단했습니다.", "Formatting is blocked because the partition size could not be verified.");
                case "not-volume-root":
                    return T("포맷은 선택한 볼륨 루트에 이미지 적용할 때만 허용됩니다. 하위 폴더 경로는 사용할 수 없습니다.", "Formatting is allowed only when applying to the selected volume root; subdirectory paths are not allowed.");
                case "efi-system-partition":
                    return T("선택한 파티션은 UEFI EFI System Partition입니다. 부팅 파티션을 Windows 대상으로 포맷할 수 없습니다.", "The selected partition is a UEFI EFI System Partition. A boot partition cannot be formatted as the Windows target.");
                case "active-mbr-partition":
                    return T("선택한 파티션은 MBR 활성 부팅 파티션입니다. Windows 대상 포맷을 차단했습니다.", "The selected partition is an active MBR boot partition. Formatting it as the Windows target is blocked.");
                case "system-boot-disk":
                    return T("선택한 파티션이 현재 시스템/부팅 디스크에 있어 포맷을 차단했습니다.", "Formatting is blocked because the selected partition is on the current system/boot disk.");
                case "running-windows-volume":
                    return T("현재 실행 중인 Windows 볼륨은 포맷할 수 없습니다.", "The volume containing the running Windows installation cannot be formatted.");
                case "boot-target":
                    return T("Windows 대상 파티션과 별도 부팅 대상 파티션이 같습니다. 부팅 파티션은 포맷할 수 없습니다.", "The Windows target is also the separate boot target. Boot partitions cannot be formatted.");
                case "not-basic-data-partition":
                    return T("파티션 종류가 표준 GPT Basic Data 또는 MBR 데이터 파티션으로 확인되지 않아 포맷을 차단했습니다.", "Formatting is blocked because this is not a verified GPT Basic Data or MBR data partition.");
                case "unsupported-filesystem":
                    return T("현재 파일시스템을 확인할 수 없거나 지원되지 않습니다. 파일시스템이 확인되는 데이터 볼륨만 포맷할 수 있습니다.", "The current file system is unknown or unsupported. Only a data volume with a verified file system can be formatted.");
                default:
                    return T("Windows 대상 파티션의 포맷 안전 조건을 확인할 수 없습니다.", "The Windows target did not pass the formatting safety checks.");
            }
        }

        private string BuildApplyFormatConfirmation(string applyPath, DiskPartitionInfo partition, string fileSystem,
            BootPartitionSelection bootSelection)
        {
            StringBuilder details = new StringBuilder();
            details.AppendLine(T("포맷할 Windows 대상 경로: ", "Windows target to format: ") + applyPath);
            details.AppendLine(T("정확한 볼륨/파티션: ", "Exact volume/partition: ") + GetApplyPartitionDisplay(partition));
            details.AppendLine(T("새 파일시스템: ", "New file system: ") + fileSystem);
            if (bootSelection != null && bootSelection.Partition != null) {
                details.AppendLine(T("별도 부팅 대상 (포맷하지 않음): ", "Separate boot target (not formatted): ") +
                    GetBootPartitionDetails(bootSelection.Partition));
            }
            details.AppendLine(T("\n경고: 선택한 Windows 대상 파티션의 기존 파일과 데이터가 모두 영구 삭제됩니다. 이 포맷은 되돌릴 수 없습니다.",
                "\nWARNING: All existing files and data on this selected Windows target partition will be permanently erased. This format cannot be undone."));
            details.AppendLine(T("포맷이 성공한 뒤 DISM 적용이 실패하면 데이터는 삭제된 상태로 남습니다. 백업이 있고 위의 디스크/파티션/볼륨이 정확한지 확인하세요.",
                "If DISM apply fails after formatting succeeds, the data will still be erased. Confirm you have a backup and that the disk, partition, and volume above are correct."));
            details.AppendLine(T("\n이 Windows 대상 파티션만 포맷하고 적용을 계속하시겠습니까?",
                "\nFormat only this Windows target partition and continue?"));
            return details.ToString();
        }

        private static string BuildApplyFormatScript(DiskPartitionInfo expectedPartition)
        {
            if (expectedPartition == null || string.IsNullOrWhiteSpace(expectedPartition.DriveLetter) ||
                expectedPartition.DriveLetter.Length != 1 || !char.IsLetter(expectedPartition.DriveLetter[0]) ||
                expectedPartition.DiskNumber < 0 || expectedPartition.PartitionNumber < 1)
                throw new ArgumentException("A verified disk, partition, and drive letter are required.", "expectedPartition");

            Func<string, string> encodedValue = value =>
                Convert.ToBase64String(Encoding.UTF8.GetBytes(value ?? ""));
            string gptType = (expectedPartition.GptType ?? "").Trim().Trim('{', '}').ToLowerInvariant();
            string mbrType = (expectedPartition.MbrType ?? "").Trim();
            string driveLetter = expectedPartition.DriveLetter.Trim().ToUpperInvariant();
            StringBuilder script = new StringBuilder();
            script.Append("$ErrorActionPreference = 'Stop'; ");
            script.Append("$diskNumber = ").Append(expectedPartition.DiskNumber.ToString(CultureInfo.InvariantCulture)).Append("; ");
            script.Append("$partitionNumber = ").Append(expectedPartition.PartitionNumber.ToString(CultureInfo.InvariantCulture)).Append("; ");
            script.Append("$expectedLetter = '").Append(driveLetter).Append("'; ");
            script.Append("$expectedSize = [long]").Append(expectedPartition.SizeBytes.ToString(CultureInfo.InvariantCulture)).Append("; ");
            script.Append("$expectedGpt = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('").Append(encodedValue(gptType)).Append("')); ");
            script.Append("$expectedMbr = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('").Append(encodedValue(mbrType)).Append("')); ");
            script.Append("$expectedFs = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('").Append(encodedValue(expectedPartition.FileSystem)).Append("')); ");
            script.Append("$expectedLabel = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('").Append(encodedValue(expectedPartition.VolumeLabel)).Append("')); ");
            script.Append("$disk = Get-Disk -Number $diskNumber -ErrorAction Stop; ");
            script.Append("if ($disk.IsOffline -or $disk.IsReadOnly -or $disk.IsSystem -or $disk.IsBoot) { throw 'Target disk is offline, read-only, system, or boot disk.' }; ");
            script.Append("$partition = Get-Partition -DiskNumber $diskNumber -PartitionNumber $partitionNumber -ErrorAction Stop; ");
            script.Append("$volume = Get-Volume -Partition $partition -ErrorAction Stop; ");
            script.Append("$gpt = ([string]$partition.GptType).Trim().Trim('{','}').ToLowerInvariant(); ");
            script.Append("$mbr = ([string]$partition.MbrType).Trim(); ");
            script.Append("if ([string]$partition.DriveLetter -ne $expectedLetter -or [long]$partition.Size -ne $expectedSize -or ");
            script.Append("$gpt -ne $expectedGpt -or $mbr -ne $expectedMbr -or [bool]$partition.IsActive -ne ").Append(expectedPartition.IsActive ? "$true" : "$false").Append(" -or ");
            script.Append("[string]$volume.FileSystem -ne $expectedFs -or [string]$volume.FileSystemLabel -ne $expectedLabel) { throw 'Selected partition snapshot changed; formatting was blocked.' }; ");
            script.Append("if ($partition.IsActive -or $gpt -eq 'c12a7328-f81f-11d2-ba4b-00a0c93ec93b' -or ");
            script.Append("($partition.PartitionStyle -eq 'GPT' -and $gpt -ne 'ebd0a0a2-b9e5-4433-87c0-68b6b72699c7') -or ");
            script.Append("($partition.PartitionStyle -eq 'MBR' -and $mbr -notin @('IFS','7','07','0x07'))) { throw 'Selected partition is not an eligible Windows data partition.' }; ");
            script.Append("if ($expectedFs -notin @('NTFS','FAT32','exFAT')) { throw 'Current file system is unsupported.' }; ");
            script.Append("$windowsRoot = [IO.Path]::GetPathRoot($env:SystemRoot).TrimEnd([char]92); ");
            script.Append("if ($windowsRoot -eq ($expectedLetter + ':')) { throw 'Formatting the running Windows volume is blocked.' }; ");
            script.Append("Format-Volume -Partition $partition -FileSystem NTFS -Force -Confirm:$false -ErrorAction Stop | Out-Null; ");
            script.Append("$formattedVolume = Get-Volume -Partition $partition -ErrorAction Stop; ");
            script.Append("if ([string]$formattedVolume.FileSystem -ne 'NTFS') { throw 'Post-format verification did not confirm NTFS.' }; ");
            script.Append("Write-Output 'FORMAT_OK|Disk=' + $diskNumber + '|Partition=' + $partitionNumber + '|Drive=' + $expectedLetter + ':|FileSystem=NTFS';");
            return script.ToString();
        }

        private void RunApplyFormatAsync(string script, Action<int, string, string, TimeSpan, bool> onComplete)
        {
            isCancelRequested = false;
            DateTime startedAt = DateTime.Now;
            ThreadPool.QueueUserWorkItem(state => {
                int exitCode = -1;
                string processError = null;
                string output = "";
                bool cancelled = false;
                Process process = null;
                StringBuilder outputBuilder = new StringBuilder();
                StringBuilder errorBuilder = new StringBuilder();
                object outputLock = new object();
                try {
                    ProcessStartInfo psi = new ProcessStartInfo {
                        FileName = "powershell.exe",
                        Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " +
                            Convert.ToBase64String(Encoding.Unicode.GetBytes(script)),
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.Default,
                        StandardErrorEncoding = Encoding.Default,
                        CreateNoWindow = true
                    };
                    process = new Process { StartInfo = psi };
                    process.OutputDataReceived += (sender, e) => {
                        if (e.Data == null) return;
                        lock (outputLock) outputBuilder.AppendLine(e.Data);
                        SafeUiInvoke(() => txtCapLog.AppendText(e.Data + "\r\n"));
                    };
                    process.ErrorDataReceived += (sender, e) => {
                        if (e.Data == null) return;
                        lock (outputLock) errorBuilder.AppendLine(e.Data);
                        SafeUiInvoke(() => txtCapLog.AppendText(e.Data + "\r\n"));
                    };
                    lock (processLock) currentProcess = process;
                    process.Start();
                    process.BeginOutputReadLine();
                    process.BeginErrorReadLine();
                    process.WaitForExit();
                    process.WaitForExit();
                    exitCode = process.ExitCode;
                } catch (Exception ex) {
                    processError = ex.Message;
                } finally {
                    lock (processLock) {
                        if (Object.ReferenceEquals(currentProcess, process)) currentProcess = null;
                    }
                    if (process != null) process.Dispose();
                }
                lock (outputLock) {
                    output = outputBuilder.ToString();
                    string processOutputError = errorBuilder.ToString();
                    if (!string.IsNullOrWhiteSpace(processOutputError))
                        processError = string.IsNullOrWhiteSpace(processError) ? processOutputError.Trim() : processError + Environment.NewLine + processOutputError.Trim();
                }
                cancelled = isCancelRequested;
                TimeSpan elapsed = DateTime.Now - startedAt;
                SafeUiInvoke(() => {
                    if (onComplete != null) onComplete(exitCode, processError, output, elapsed, cancelled);
                });
            });
        }

        private DiskPartitionInfo FindPartitionForPath(List<DiskPartitionInfo> partitions, string path)
        {
            string fullPath = Path.GetFullPath(path);
            if (!fullPath.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)) {
                fullPath += Path.DirectorySeparatorChar;
            }
            DiskPartitionInfo bestMatch = null;
            int bestPathLength = -1;
            foreach (DiskPartitionInfo partition in partitions) {
                if (partition.AccessPaths == null) continue;
                foreach (string accessPath in partition.AccessPaths) {
                    if (string.IsNullOrWhiteSpace(accessPath)) continue;
                    string root = accessPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    root += Path.DirectorySeparatorChar;
                    if (root.Length > bestPathLength &&
                        fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)) {
                        bestMatch = partition;
                        bestPathLength = root.Length;
                    }
                }
            }
            return bestMatch;
        }

        private static DiskPartitionInfo FindPartitionByDriveLetter(List<DiskPartitionInfo> partitions, string driveLetter)
        {
            if (string.IsNullOrEmpty(driveLetter)) return null;
            foreach (DiskPartitionInfo partition in partitions) {
                if (string.Equals(partition.DriveLetter, driveLetter, StringComparison.OrdinalIgnoreCase)) return partition;
            }
            return null;
        }

        private static DiskPartitionInfo FindPartitionByNumber(List<DiskPartitionInfo> partitions, int diskNumber, int partitionNumber)
        {
            foreach (DiskPartitionInfo partition in partitions) {
                if (partition.DiskNumber == diskNumber && partition.PartitionNumber == partitionNumber) return partition;
            }
            return null;
        }

        private static string GetBootPartitionQueueValue(DiskPartitionInfo partition)
        {
            return partition == null ? "" : string.Format(CultureInfo.InvariantCulture,
                "partition:{0}:{1}", partition.DiskNumber, partition.PartitionNumber);
        }

        private static DiskPartitionInfo FindQueuedBootPartition(List<DiskPartitionInfo> partitions, string target)
        {
            if (string.IsNullOrWhiteSpace(target)) return null;
            string value = target.Trim();
            if (value.StartsWith("partition:", StringComparison.OrdinalIgnoreCase)) {
                string[] fields = value.Split(':');
                int diskNumber, partitionNumber;
                if (fields.Length != 3 ||
                    !int.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out diskNumber) ||
                    !int.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out partitionNumber)) return null;
                return FindPartitionByNumber(partitions, diskNumber, partitionNumber);
            }
            string normalizedDrive = value.TrimEnd(':', '\\', '/');
            if (normalizedDrive.Length == 1 && char.IsLetter(normalizedDrive[0])) {
                DiskPartitionInfo byLetter = FindPartitionByDriveLetter(partitions, normalizedDrive.Substring(0, 1));
                if (byLetter != null) return byLetter;
            }
            Match displayMatch = Regex.Match(value, @"\bDisk\s+(\d+)\s+(?:P\s*|Partition\s+)(\d+)\b", RegexOptions.IgnoreCase);
            if (displayMatch.Success) {
                int diskNumber, partitionNumber;
                if (int.TryParse(displayMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out diskNumber) &&
                    int.TryParse(displayMatch.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out partitionNumber)) {
                    return FindPartitionByNumber(partitions, diskNumber, partitionNumber);
                }
            }
            return null;
        }

        private string GetBootPartitionDisplay(DiskPartitionInfo partition)
        {
            return GetBootPartitionDetails(partition);
        }

        private string GetBootPartitionDetails(DiskPartitionInfo partition)
        {
            string role = partition.IsEfiSystemPartition ? "EFI System Partition (ESP)" :
                (partition.PartitionStyle == "MBR" && partition.IsActive ? "Active BIOS system partition" : "Partition");
            string drive = string.IsNullOrEmpty(partition.DriveLetter)
                ? T("드라이브 문자 없음", "no drive letter")
                : partition.DriveLetter + @":\";
            string label = string.IsNullOrWhiteSpace(partition.VolumeLabel)
                ? T("(레이블 없음)", "(no label)")
                : partition.VolumeLabel;
            string style = string.IsNullOrWhiteSpace(partition.PartitionStyle) ? T("형식 미확인", "style unknown") : partition.PartitionStyle;
            string systemDisk = partition.IsSystemDisk ? T(" / 현재 시스템·부팅 디스크", " / current system/boot disk") : "";
            return string.Format(T("{0} | 볼륨: {1} | 디스크 {2} 파티션 {3} | {4} | {5} | {6} ({7:N0} MB){8}",
                "{0} | Volume: {1} | Disk {2} Partition {3} | {4} | {5} | {6} ({7:N0} MB){8}"),
                drive, label, partition.DiskNumber, partition.PartitionNumber, style, role,
                string.IsNullOrEmpty(partition.FileSystem) ? T("파일시스템 없음", "no filesystem") : partition.FileSystem,
                partition.SizeBytes / (1024.0 * 1024.0), systemDisk);
        }

        private void ShowBootPartitionPicker(Action<DiskPartitionInfo> onSelected)
        {
            List<DiskPartitionInfo> partitions;
            try {
                partitions = GetDiskPartitions();
            } catch (Exception ex) {
                MessageBox.Show(T("파티션 목록을 읽을 수 없습니다: ", "Could not read the partition list: ") + ex.Message,
                    T("오류", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            Form picker = new Form {
                Text = T("부팅 파일 대상 파티션 선택", "Select boot/system partition"),
                Size = new Size(620, 370),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false
            };
            Label note = new Label {
                Location = new Point(12, 10),
                Size = new Size(580, 40),
                Text = T("시스템 파티션(부팅 파일 대상)을 선택하세요. 선택한 파티션은 포맷하지 않지만 기존 BCD/부팅 파일은 갱신될 수 있습니다.",
                    "Choose the system partition (boot files target). It will not be formatted, but existing BCD/boot files may be updated.")
            };
            ListBox list = new ListBox { Location = new Point(12, 55), Size = new Size(580, 230) };
            List<DiskPartitionInfo> choices = new List<DiskPartitionInfo>();
            foreach (DiskPartitionInfo partition in partitions) {
                if (partition.IsEfiSystemPartition || partition.IsActive || !string.IsNullOrEmpty(partition.FileSystem)) {
                    choices.Add(partition);
                    list.Items.Add(GetBootPartitionDetails(partition));
                }
            }
            Button select = new Button { Location = new Point(402, 295), Size = new Size(90, 30), Text = T("선택", "Select"), Enabled = false };
            Button cancel = new Button { Location = new Point(502, 295), Size = new Size(90, 30), Text = T("취소", "Cancel"), DialogResult = DialogResult.Cancel };
            list.SelectedIndexChanged += (s, e) => select.Enabled = list.SelectedIndex >= 0;
            select.Click += (s, e) => {
                if (list.SelectedIndex < 0) return;
                DiskPartitionInfo selected = choices[list.SelectedIndex];
                picker.DialogResult = DialogResult.OK;
                picker.Close();
                if (onSelected != null) onSelected(selected);
            };
            picker.Controls.Add(note); picker.Controls.Add(list); picker.Controls.Add(select); picker.Controls.Add(cancel);
            picker.CancelButton = cancel;
            ApplyThemeToForm(picker);
            picker.ShowDialog(this);
        }

        private BootPartitionSelection ResolveBootPartition(List<DiskPartitionInfo> partitions, DiskPartitionInfo osPartition,
            int requestedBootMode, bool autoMatch, string input, DiskPartitionInfo selectedPartition, string selectedText)
        {
            DiskPartitionInfo target = null;
            bool selectedFromPicker = selectedPartition != null && string.Equals(input, selectedText, StringComparison.Ordinal);
            if (selectedFromPicker) {
                target = FindPartitionByNumber(partitions, selectedPartition.DiskNumber, selectedPartition.PartitionNumber);
                if (target == null) throw new InvalidOperationException(T("선택한 파티션이 더 이상 존재하지 않습니다.", "The selected partition is no longer available."));
            } else if (!string.IsNullOrWhiteSpace(input)) {
                string normalized = input.Trim().TrimEnd(':', '\\', '/');
                if (normalized.Length != 1 || !char.IsLetter(normalized[0])) {
                    throw new InvalidOperationException(T("시스템 파티션은 드라이브 문자(예: S:)를 입력하거나 [선택...]에서 지정하세요.",
                        "Enter a system partition drive letter (e.g. S:) or choose it with [Select...]."));
                }
                target = FindPartitionByDriveLetter(partitions, normalized.Substring(0, 1));
                if (target == null) throw new InvalidOperationException(T("입력한 드라이브 문자의 파티션을 찾을 수 없습니다.", "No partition was found for the entered drive letter."));
            }

            int effectiveMode = requestedBootMode;
            if (target == null) {
                if (!autoMatch) throw new InvalidOperationException(T("자동 매칭이 꺼져 있습니다. [선택...]으로 시스템 파티션을 지정하세요.",
                    "Automatic matching is disabled. Choose a system partition with [Select...]."));
                if (requestedBootMode == 3) throw new InvalidOperationException(T("ALL 모드는 안전한 자동 매칭을 지원하지 않습니다. 시스템 파티션을 직접 선택하세요.",
                    "ALL mode cannot be matched safely. Select the system partition manually."));
                if (effectiveMode == 0) {
                    if (osPartition.PartitionStyle == "GPT") effectiveMode = 1;
                    else if (osPartition.PartitionStyle == "MBR") effectiveMode = 2;
                    else throw new InvalidOperationException(T("대상 디스크의 파티션 형식을 확인할 수 없습니다.", "Could not determine the target disk partition style."));
                }

                List<DiskPartitionInfo> candidates = new List<DiskPartitionInfo>();
                foreach (DiskPartitionInfo partition in partitions) {
                    if (partition.DiskNumber != osPartition.DiskNumber) continue;
                    if (IsBootPartitionCompatible(partition, effectiveMode)) candidates.Add(partition);
                }
                if (candidates.Count != 1) return null;
                target = candidates[0];
            } else if (effectiveMode == 0) {
                if (target.IsEfiSystemPartition && target.PartitionStyle == "GPT") effectiveMode = 1;
                else if (target.PartitionStyle == "MBR" && target.IsActive) effectiveMode = 2;
                else throw new InvalidOperationException(T("자동 부트 방식에서는 UEFI ESP 또는 MBR 활성 파티션만 선택할 수 있습니다.",
                    "Auto mode requires either a UEFI EFI System Partition or an active MBR partition."));
            }

            if (!IsBootPartitionCompatible(target, effectiveMode)) {
                throw new InvalidOperationException(T("선택한 파티션이 지정한 부트 방식과 일치하지 않습니다. UEFI는 FAT32 ESP, BIOS는 MBR 활성 파티션이 필요합니다.",
                    "The selected partition does not match the boot mode. UEFI requires a FAT32 ESP; BIOS requires an active MBR partition."));
            }
            return new BootPartitionSelection { Partition = target, BootModeIndex = effectiveMode };
        }

        private bool IsBootPartitionCompatible(DiskPartitionInfo partition, int bootMode)
        {
            bool uefi = partition.PartitionStyle == "GPT" && partition.IsEfiSystemPartition &&
                string.Equals(partition.FileSystem, "FAT32", StringComparison.OrdinalIgnoreCase);
            bool bios = partition.PartitionStyle == "MBR" && partition.IsActive &&
                (string.Equals(partition.FileSystem, "NTFS", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(partition.FileSystem, "FAT32", StringComparison.OrdinalIgnoreCase));
            if (bootMode == 1) return uefi;
            if (bootMode == 2) return bios;
            if (bootMode == 3) return uefi || bios;
            return false;
        }

        private string BuildBootPartitionConfirmation(string applyDir, DiskPartitionInfo osPartition, BootPartitionSelection selection)
        {
            string mode = selection.BootModeIndex == 1 ? "UEFI" : (selection.BootModeIndex == 2 ? "BIOS" : "ALL");
            string differentDisk = selection.Partition.DiskNumber == osPartition.DiskNumber
                ? ""
                : T("\n주의: 부팅 파티션이 Windows 대상과 다른 디스크에 있습니다.", "\nWarning: the boot partition is on a different disk than the Windows target.");
            string systemDisk = selection.Partition.IsSystemDisk
                ? T("\n주의: 현재 시스템/부팅 디스크의 파티션입니다.", "\nWarning: this is a partition on the current system/boot disk.")
                : "";
            return string.Format(T("Windows 대상: {0} ({1})\n부팅 파일 대상: {2}\n부트 방식: {3}{4}{5}\n\nbcdboot가 선택한 파티션의 기존 부팅 파일/BCD를 갱신할 수 있습니다. 파티션을 포맷하지는 않습니다.\n계속할까요?",
                "Windows target: {0} ({1})\nBoot files target: {2}\nBoot mode: {3}{4}{5}\n\nbcdboot may update existing boot files/BCD on the selected partition. It will not format the partition.\nContinue?"),
                applyDir, GetBootPartitionDetails(osPartition), GetBootPartitionDetails(selection.Partition), mode, differentDisk, systemDisk);
        }

        private string BuildPostApplyBootGuidance(bool bcdbootRan, int exitCode)
        {
            if (!bcdbootRan) {
                return T("부팅 구성은 실행하지 않았으며 실제 부팅도 확인되지 않았습니다. 부팅 파일이 준비되어 있는지 확인한 뒤, 펌웨어 부팅 모드/순서를 맞추고 대상 디스크에서 직접 부팅을 시험하세요.",
                    "Boot-file configuration was not run, and actual boot has not been tested. Confirm boot files are prepared, match the firmware boot mode/order, and test booting from the target disk.");
            }
            if (exitCode == 0) {
                return T("bcdboot가 부팅 파일 구성을 완료했지만 실제 부팅 성공을 보장하지는 않습니다. 재시작 후 펌웨어 모드(UEFI/BIOS)와 부팅 순서를 확인하고 대상 디스크에서 Windows가 시작되는지 시험하세요. 확인 전에는 기존 부팅 디스크나 항목을 제거하지 마세요.",
                    "bcdboot completed, but this does not prove the system will boot. Restart, confirm firmware mode (UEFI/BIOS) and boot order, then test Windows from the target disk. Keep existing boot disks/entries until verified.");
            }
            return T("bcdboot가 성공하지 않았고 실제 부팅도 확인되지 않았습니다. 로그와 대상 파티션을 확인하고, 수정 후 펌웨어 모드/순서를 맞춰 대상 디스크에서 부팅을 시험하세요.",
                "bcdboot did not succeed and actual boot has not been tested. Check the log and target partition, then correct the setup and test booting from the target disk with the matching firmware mode/order.");
        }

        private string RunPowerShellPartitionCommand(string script)
        {
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes("$ErrorActionPreference = 'Stop'; " + script));
            ProcessStartInfo psi = new ProcessStartInfo {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + encoded,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.Default,
                StandardErrorEncoding = Encoding.Default,
                CreateNoWindow = true
            };
            string output;
            string error;
            int exitCode = RunProcessAndCapture(psi, out output, out error);
            if (exitCode != 0) throw new InvalidOperationException(string.IsNullOrWhiteSpace(error) ? "PowerShell partition command failed." : error.Trim());
            return output.Trim();
        }

        private int RunProcessAndCapture(ProcessStartInfo startInfo, out string output, out string error)
        {
            return RunProcessAndCapture(startInfo, out output, out error, 0);
        }

        private int RunProcessAndCapture(ProcessStartInfo startInfo, out string output, out string error, int timeoutMilliseconds)
        {
            StringBuilder outputBuilder = new StringBuilder();
            StringBuilder errorBuilder = new StringBuilder();
            using (Process process = new Process()) {
                process.StartInfo = startInfo;
                process.OutputDataReceived += (sender, e) => {
                    if (e.Data != null) outputBuilder.AppendLine(e.Data);
                };
                process.ErrorDataReceived += (sender, e) => {
                    if (e.Data != null) errorBuilder.AppendLine(e.Data);
                };
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                if (timeoutMilliseconds > 0 && !process.WaitForExit(timeoutMilliseconds)) {
                    try { process.Kill(); } catch { }
                    process.WaitForExit();
                    process.WaitForExit();
                    output = outputBuilder.ToString();
                    error = errorBuilder.ToString();
                    throw new TimeoutException("The read-only PowerShell/WMI diagnostic probe exceeded its timeout.");
                }
                process.WaitForExit();
                process.WaitForExit();
                output = outputBuilder.ToString();
                error = errorBuilder.ToString();
                return process.ExitCode;
            }
        }

        private void RunBcdbootAfterApply(string applyDir, BootPartitionSelection selection, TimeSpan applyElapsed, string unattendMsg)
        {
            string winDir = Path.Combine(applyDir, "Windows");
            if (!Directory.Exists(winDir)) {
                txtCapLog.AppendText("안내: Windows 폴더가 없어 bcdboot 부팅 구성을 건너뜁니다.\r\n");
                string bootGuide = BuildPostApplyBootGuidance(false, -1);
                txtCapLog.AppendText(bootGuide + "\r\n");
                MessageBox.Show(string.Format("이미지 적용이 완료되었습니다!\n소요 시간: {0}\n대상 폴더: {1}{2}\n\n{3}",
                    FormatElapsed(applyElapsed), applyDir, unattendMsg, bootGuide), "성공", MessageBoxButtons.OK, MessageBoxIcon.Information);
                HandleCompletionActions();
                return;
            }

            txtCapLog.AppendText("부트 영역(bcdboot) 구성 진행 중...\r\n");
            SetTaskRunningState(true, null);
            StartAnimation(prgCap, lblCapProgress, "bcdboot 부팅 구성");

            ThreadPool.QueueUserWorkItem(st => {
                string bcdLog = "";
                int ec = -1;
                string tempAssignedLetter = null;
                string cleanupError = null;
                string bootLetter = selection.Partition.DriveLetter;
                try {
                    if (selection == null || selection.Partition == null) {
                        throw new InvalidOperationException("No validated boot partition was provided.");
                    }
                    if (string.IsNullOrEmpty(bootLetter)) {
                        string occupied = "";
                        foreach (DriveInfo drive in DriveInfo.GetDrives()) {
                            if (drive.Name.Length >= 1 && char.IsLetter(drive.Name[0])) occupied += drive.Name.Substring(0, 1).ToUpperInvariant();
                        }
                        foreach (char candidate in "SZYXWVUTRQPONMLKJIHGFED") {
                            if (occupied.IndexOf(candidate) < 0) {
                                tempAssignedLetter = candidate.ToString();
                                break;
                            }
                        }
                        if (string.IsNullOrEmpty(tempAssignedLetter)) {
                            throw new InvalidOperationException(T("임시 드라이브 문자를 사용할 수 없습니다.", "No temporary drive letter is available."));
                        }
                        DiskPartitionInfo target = selection.Partition;
                        string verify = RunPowerShellPartitionCommand(string.Format(
                            "$p = Get-Partition -DiskNumber {0} -PartitionNumber {1} -ErrorAction Stop; " +
                            "Set-Partition -InputObject $p -NewDriveLetter '{2}' -ErrorAction Stop; " +
                            "$v = Get-Partition -DriveLetter '{2}' -ErrorAction Stop; " +
                            "if ($v.DiskNumber -ne {0} -or $v.PartitionNumber -ne {1}) {{ throw 'Assigned drive letter resolves to a different partition.' }}; " +
                            "'{0}|{1}'", target.DiskNumber, target.PartitionNumber, tempAssignedLetter));
                        bootLetter = tempAssignedLetter;
                        bcdLog += "Temporary drive letter assigned: " + bootLetter + ":\r\n" + verify + "\r\n";
                    } else {
                        DiskPartitionInfo target = selection.Partition;
                        RunPowerShellPartitionCommand(string.Format(
                            "$p = Get-Partition -DriveLetter '{0}' -ErrorAction Stop; " +
                            "if ($p.DiskNumber -ne {1} -or $p.PartitionNumber -ne {2}) {{ throw 'Drive letter now resolves to a different partition.' }}",
                            bootLetter, target.DiskNumber, target.PartitionNumber));
                    }

                    string bootMode = selection.BootModeIndex == 1 ? "UEFI" :
                        (selection.BootModeIndex == 2 ? "BIOS" : "ALL");
                    string bcdArgs = string.Format("\"{0}\" /s {1}: /f {2}", winDir, bootLetter, bootMode);

                    ProcessStartInfo psiBcd = new ProcessStartInfo {
                        FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "bcdboot.exe"),
                        Arguments = bcdArgs,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = Encoding.Default,
                        StandardErrorEncoding = Encoding.Default,
                        CreateNoWindow = true
                    };
                    if (isWinPe) AppendWinPeRecoveryLog("BCDBOOT COMMAND: " + psiBcd.FileName + " " + bcdArgs +
                        "; BootTarget=" + GetApplyPartitionDisplay(selection.Partition));
                    string bcdOut;
                    string bcdError;
                    ec = RunProcessAndCapture(psiBcd, out bcdOut, out bcdError);
                    bcdLog += bcdOut + "\r\n" + bcdError;
                    if (isWinPe) AppendWinPeRecoveryLog("BCDBOOT OUTPUT: " + bcdOut + "\r\n" + bcdError +
                        "\r\nExitCode=" + ec.ToString(CultureInfo.InvariantCulture));
                } catch (Exception ex) {
                    bcdLog = ex.Message;
                } finally {
                    if (!string.IsNullOrEmpty(tempAssignedLetter)) {
                        try {
                            DiskPartitionInfo target = selection.Partition;
                            string cleanup = RunPowerShellPartitionCommand(string.Format(
                                "$p = Get-Partition -DiskNumber {0} -PartitionNumber {1} -ErrorAction Stop; " +
                                "if ($p.DriveLetter -eq '{2}') {{ Remove-PartitionAccessPath -InputObject $p -AccessPath '{2}:\\' -ErrorAction Stop }}",
                                target.DiskNumber, target.PartitionNumber, tempAssignedLetter));
                            bcdLog += "\r\nTemporary drive letter removed: " + tempAssignedLetter + ":\r\n" + cleanup;
                        } catch (Exception ex) {
                            cleanupError = ex.Message;
                            bcdLog += "\r\n" + T("임시 드라이브 문자 정리 실패: ", "Failed to remove temporary drive letter: ") + cleanupError;
                        }
                    }
                }

                SafeUiInvoke(() => {
                    StopAnimation(prgCap, lblCapProgress);
                    SetTaskRunningState(false, null);
                    txtCapLog.AppendText(bcdLog.Trim() + "\r\n");
                    bool success = ec == 0 && string.IsNullOrEmpty(cleanupError);
                    if (isWinPe) AppendWinPeRecoveryLog("BCDBOOT FINAL RESULT: " + (success ? "succeeded" : "failed") +
                        "; CleanupError=" + (cleanupError ?? "") + "\r\nWORKFLOW OUTPUT:\r\n" + bcdLog);
                    string bcdStatus = success ? "\n• bcdboot 부팅 구성 완료!" :
                        string.Format("\n• bcdboot 또는 파티션 정리 실패 (ExitCode: {0})", ec);
                    string bootGuide = BuildPostApplyBootGuidance(true, ec);
                    LogToFile("이미지 적용 + bcdboot 결과(ExitCode:" + ec + "): " + applyDir);
                    MessageBox.Show(string.Format("이미지 적용 및 부팅 구성 작업이 완료되었습니다!\n소요 시간: {0}\n대상 폴더: {1}{2}{3}\n\n{4}",
                        FormatElapsed(applyElapsed), applyDir, unattendMsg, bcdStatus, bootGuide),
                        success ? "성공" : "부분 완료", MessageBoxButtons.OK, success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                    HandleCompletionActions();
                });
            });
        }

        private void BtnWinPeKit_Click(object sender, EventArgs e)
        {
            FolderBrowserDialog dlg = new FolderBrowserDialog { Description = "WinPE용 캡처/복원 배치 키트를 저장할 폴더(예: USB 루트)를 선택하세요." };
            if (Directory.Exists(txtOut.Text)) dlg.SelectedPath = txtOut.Text;
            if (dlg.ShowDialog() != DialogResult.OK) return;

            string dir = dlg.SelectedPath;
            EnsureWimScriptFile(dir);

            StringBuilder capBat = new StringBuilder();
            capBat.AppendLine("@echo off");
            capBat.AppendLine("chcp 65001 >nul");
            capBat.AppendLine("echo ===================================================");
            capBat.AppendLine("echo  AhBi_WimToolkit WinPE OS Capture Kit (v" + GetAppVersionString() + ")");
            capBat.AppendLine("echo ===================================================");
            capBat.AppendLine("set /p SRC_DRV=캡처할 Windows 드라이브 문자 입력 (예: C 또는 D): ");
            capBat.AppendLine("set /p OUT_WIM=저장할 WIM 전체 경로 입력 (예: E:\\Windows_Backup.wim): ");
            capBat.AppendLine("set /p IMG_NAME=이미지 이름 입력 (기본값 WindowsOS): ");
            capBat.AppendLine("if \"%IMG_NAME%\"==\"\" set \"IMG_NAME=WindowsOS\"");
            capBat.AppendLine("dism.exe /Capture-Image /ImageFile:\"%OUT_WIM%\" /CaptureDir:\"%SRC_DRV%:\\\" /Name:\"%IMG_NAME%\" /ConfigFile:\"%~dp0wimscript.ini\" /Compress:max /CheckIntegrity /Verify");
            capBat.AppendLine("pause");

            StringBuilder appBat = new StringBuilder();
            appBat.AppendLine("@echo off");
            appBat.AppendLine("chcp 65001 >nul");
            appBat.AppendLine("echo ===================================================");
            appBat.AppendLine("echo  AhBi_WimToolkit WinPE OS Apply Kit (v" + GetAppVersionString() + ")");
            appBat.AppendLine("echo ===================================================");
            appBat.AppendLine("setlocal EnableDelayedExpansion");
            appBat.AppendLine("set /p SRC_WIM=적용할 WIM 파일 전체 경로 입력 (예: E:\\Windows_Backup.wim): ");
            appBat.AppendLine("if not exist \"%SRC_WIM%\" (echo [ERROR] WIM 파일을 찾을 수 없습니다.& pause & exit /b 1)");
            appBat.AppendLine("dism.exe /Get-WimInfo /WimFile:\"%SRC_WIM%\"");
            appBat.AppendLine("if errorlevel 1 (echo [ERROR] 이미지 Index 목록을 읽지 못했습니다.& pause & exit /b 1)");
            appBat.AppendLine("set /p IMG_IDX=위 목록에서 적용할 Index 번호를 입력하세요 (기본값 없음): ");
            appBat.AppendLine("if not defined IMG_IDX (echo [ERROR] Index 번호를 입력해야 합니다.& pause & exit /b 1)");
            appBat.AppendLine("set \"IDX_INVALID=\"");
            appBat.AppendLine("for /f \"delims=0123456789\" %%A in (\"!IMG_IDX!\") do set \"IDX_INVALID=1\"");
            appBat.AppendLine("if defined IDX_INVALID (echo [ERROR] Index는 숫자만 입력할 수 있습니다.& pause & exit /b 1)");
            appBat.AppendLine("dism.exe /Get-WimInfo /WimFile:\"%SRC_WIM%\" /Index:!IMG_IDX! >nul");
            appBat.AppendLine("if errorlevel 1 (echo [ERROR] 입력한 Index가 이미지에 없습니다.& pause & exit /b 1)");
            appBat.AppendLine("set /p DST_DRV=적용할 Windows 대상 드라이브 문자 입력 (예: W 또는 C): ");
            appBat.AppendLine("if not defined DST_DRV (echo [ERROR] 대상 드라이브 문자를 입력해야 합니다.& pause & exit /b 1)");
            appBat.AppendLine("dism.exe /Apply-Image /ImageFile:\"%SRC_WIM%\" /Index:!IMG_IDX! /ApplyDir:\"%DST_DRV%:\\\" /CheckIntegrity /Verify");
            appBat.AppendLine("if %errorlevel% equ 0 (");
            appBat.AppendLine("    if exist \"%~dp0autounattend.xml\" (");
            appBat.AppendLine("        findstr /i /c:\"BypassTPMCheck\" /c:\"BypassRAMCheck\" /c:\"BypassSecureBootCheck\" /c:\"BypassCPUCheck\" /c:\"BypassStorageCheck\" \"%~dp0autounattend.xml\" >nul");
            appBat.AppendLine("        if errorlevel 1 (");
            appBat.AppendLine("            if not exist \"%DST_DRV%:\\Windows\\Panther\" mkdir \"%DST_DRV%:\\Windows\\Panther\"");
            appBat.AppendLine("            copy /y \"%~dp0autounattend.xml\" \"%DST_DRV%:\\Windows\\Panther\\unattend.xml\" >nul");
            appBat.AppendLine("            echo [INFO] autounattend.xml applied.");
            appBat.AppendLine("        ) else (");
            appBat.AppendLine("            echo [WARN] LabConfig commands run only during Windows Setup windowsPE; not copied to Panther after image apply.");
            appBat.AppendLine("            echo [INFO] To use the optional settings, place this answer file at the Windows installation media root before Setup.");
            appBat.AppendLine("        )");
            appBat.AppendLine("    )");
            appBat.AppendLine("    echo.");
            appBat.AppendLine("    echo [부팅 구성] 1=자동  2=UEFI(부트드라이브 지정)  3=BIOS(부트드라이브 지정)  N=건너뛰기");
            appBat.AppendLine("    set /p BCD_MODE=선택 (1/2/3/N): ");
            appBat.AppendLine("    if \"%BCD_MODE%\"==\"1\" bcdboot %DST_DRV%:\\Windows");
            appBat.AppendLine("    if \"%BCD_MODE%\"==\"2\" (");
            appBat.AppendLine("        set /p BOOT_DRV=EFI 시스템 파티션 드라이브 문자 입력 (예: S): ");
            appBat.AppendLine("        bcdboot %DST_DRV%:\\Windows /s %BOOT_DRV%: /f UEFI");
            appBat.AppendLine("    )");
            appBat.AppendLine("    if \"%BCD_MODE%\"==\"3\" (");
            appBat.AppendLine("        set /p BOOT_DRV=시스템 예약 파티션 드라이브 문자 입력 (예: S): ");
            appBat.AppendLine("        bcdboot %DST_DRV%:\\Windows /s %BOOT_DRV%: /f BIOS");
            appBat.AppendLine("    )");
            appBat.AppendLine(")");
            appBat.AppendLine("pause");

            File.WriteAllText(Path.Combine(dir, "WinPE_Capture.bat"), capBat.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(dir, "WinPE_Apply.bat"), appBat.ToString(), new UTF8Encoding(false));

            txtCapLog.AppendText("WinPE 배치 키트 생성 완료: " + dir + " (WinPE_Capture.bat, WinPE_Apply.bat, wimscript.ini)\r\n");
            MessageBox.Show("WinPE용 배치 키트 생성이 완료되었습니다!\n폴더: " + dir + "\n• WinPE_Capture.bat\n• WinPE_Apply.bat\n• wimscript.ini", "생성 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void BtnMountImg_Click(object sender, EventArgs e)
        {
            if (isTaskRunning) { MessageBox.Show("이미 다른 작업이 진행 중입니다.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            string wimPath = txtMntWim.Text;
            string mntDir = txtMntDir.Text;
            int idx;
            if (!File.Exists(wimPath)) { MessageBox.Show("대상 WIM 파일을 찾을 수 없습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
            if (!TryGetMountIndex(out idx)) {
                MessageBox.Show(T("원본 WIM의 Index 목록을 조회하고 마운트할 항목을 선택하세요. 원본이 바뀌었다면 다시 조회해야 합니다.",
                    "Load the source WIM indexes and select one to mount. Reload the list if the source changed."),
                    T("Index 선택 필요", "Index selection required"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try {
                wimPath = Path.GetFullPath(wimPath);
                mntDir = Path.GetFullPath(mntDir);
            } catch (Exception ex) {
                MessageBox.Show(T("WIM 또는 마운트 폴더 경로가 올바르지 않습니다: ", "The WIM or mount-directory path is invalid: ") + ex.Message,
                    T("경로 오류", "Path error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (IsCaptureOutputInsideSource(mntDir, wimPath)) {
                MessageBox.Show(T("원본 WIM이 마운트 폴더 안에 있습니다. 마운트 중 원본 접근 충돌을 피하려면 별도 폴더를 선택하세요.",
                    "The source WIM is inside the mount directory. Choose a separate folder to avoid source conflicts during mounting."),
                    T("경로 충돌", "Path conflict"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (Directory.Exists(mntDir)) {
                try {
                    if (Directory.GetFileSystemEntries(mntDir).Length != 0) {
                        MessageBox.Show(T("마운트 대상 폴더가 비어 있지 않습니다. 기존 파일을 보존하기 위해 마운트를 중단했습니다.",
                            "The mount directory is not empty. Mounting was stopped to preserve its existing contents."),
                            T("마운트 폴더 사용 중", "Mount directory is not empty"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                } catch (Exception ex) {
                    MessageBox.Show(T("마운트 폴더 내용을 확인할 수 없습니다: ", "Could not inspect mount directory: ") + ex.Message,
                        T("사전 점검 실패", "Preflight failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }
            try {
                ProcessStartInfo statusPsi = new ProcessStartInfo {
                    FileName = "dism.exe",
                    Arguments = "/Get-MountedWimInfo",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.Default,
                    StandardErrorEncoding = Encoding.Default,
                    CreateNoWindow = true
                };
                string mountedOutput;
                string mountedError;
                int statusCode = RunProcessAndCapture(statusPsi, out mountedOutput, out mountedError);
                if (statusCode != 0) {
                    MessageBox.Show(T("DISM 마운트 목록을 읽지 못했습니다. 기존 마운트와 충돌하지 않는지 확인할 수 없어 작업을 시작하지 않았습니다.",
                        "Could not read the DISM mount list. The operation was stopped because an existing mount conflict could not be ruled out."),
                        T("마운트 상태 확인 실패", "Mount status check failed"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                foreach (MountedWimInfo mounted in ParseMountedWimInfo(mountedOutput)) {
                    string mountedPath = "";
                    try { mountedPath = Path.GetFullPath(mounted.MountDirectory).TrimEnd('\\', '/'); } catch { }
                    if (string.Equals(mountedPath, mntDir.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)) {
                        MessageBox.Show(T("선택한 폴더가 이미 DISM 마운트 목록에 있습니다. 기존 이미지 상태를 먼저 확인하세요.",
                            "The selected directory is already registered as a DISM mount. Inspect its current image state first."),
                            T("기존 마운트 감지", "Existing mount detected"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }
            } catch (Exception ex) {
                MessageBox.Show(T("기존 DISM 마운트 상태를 확인하지 못했습니다: ", "Could not verify existing DISM mounts: ") + ex.Message,
                    T("사전 점검 실패", "Preflight failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            string selectedImage = cmbMntIndex.SelectedItem == null ? "Index " + idx : cmbMntIndex.SelectedItem.ToString();
            if (!ConfirmDestinationPreflight(T("WIM 이미지 마운트", "Mount WIM image"), wimPath,
                mntDir, true, 0, selectedImage, T("펌웨어/파티션 변경 없음", "No firmware/partition changes"))) return;
            if (!Directory.Exists(mntDir)) {
                try { Directory.CreateDirectory(mntDir); }
                catch (Exception ex) {
                    MessageBox.Show(T("마운트 폴더를 만들 수 없습니다: ", "Could not create the mount directory: ") + ex.Message,
                        T("폴더 생성 실패", "Directory creation failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }

            txtMntLog.AppendText("===========================================\r\n");
            txtMntLog.AppendText(string.Format("WIM 마운트 시작: {0} (Index: {1}) -> {2}\r\n", wimPath, idx, mntDir));
            LogToFile("WIM 마운트 시작: " + wimPath);

            string roFlag = chkMntReadOnly.Checked ? " /ReadOnly" : "";
            string args = string.Format("/Mount-Image /ImageFile:\"{0}\" /Index:{1} /MountDir:\"{2}\"{3}", wimPath, idx, mntDir, roFlag);
            if (BeginTrackedOperation("mount", wimPath, mntDir, idx.ToString(CultureInfo.InvariantCulture), "DISM") == null) return;
            RunDismAsync(args, txtMntLog, prgMnt, lblMntProgress, btnStopMnt, "WIM 마운트", elapsed => {
                txtMntLog.AppendText(string.Format("성공: WIM 마운트 완료! (소요: {0})\r\n", FormatElapsed(elapsed)));
                LogToFile("WIM 마운트 성공: " + mntDir);
                MessageBox.Show("WIM 이미지가 마운트되었습니다!\n폴더: " + mntDir, "성공", MessageBoxButtons.OK, MessageBoxIcon.Information);
            });
        }

        private void BtnAddDriver_Click(object sender, EventArgs e)
        {
            if (isTaskRunning) { MessageBox.Show("이미 다른 작업이 진행 중입니다.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            string mntDir = txtMntDir.Text;
            if (!Directory.Exists(mntDir)) { MessageBox.Show("유효한 마운트 폴더가 아닙니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }

            FolderBrowserDialog dlg = new FolderBrowserDialog { Description = T("주입할 드라이버(.inf 포함) 폴더를 선택하세요. (하위 폴더 포함 검색)", "Select a folder containing driver INF files (searched recursively).") };
            if (dlg.ShowDialog() != DialogResult.OK) return;
            string[] infFiles;
            Dictionary<string, int> hashes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            int duplicateFiles = 0;
            try {
                infFiles = Directory.GetFiles(dlg.SelectedPath, "*.inf", SearchOption.AllDirectories);
                foreach (string inf in infFiles) {
                    string hash = ComputeFileSha256(inf);
                    int count;
                    if (hashes.TryGetValue(hash, out count)) {
                        hashes[hash] = count + 1;
                        duplicateFiles++;
                    } else hashes.Add(hash, 1);
                }
            } catch (Exception ex) {
                MessageBox.Show(T("선택한 드라이버 폴더를 검사하지 못했습니다: ", "Could not inspect the selected driver folder: ") + ex.Message,
                    T("드라이버 검사 실패", "Driver validation failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (infFiles.Length == 0) {
                MessageBox.Show(T("선택한 폴더와 하위 폴더에서 .inf 드라이버를 찾지 못했습니다.", "No .inf driver files were found in the selected folder or its subfolders."),
                    T("드라이버 없음", "No drivers found"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (duplicateFiles > 0 && MessageBox.Show(string.Format(T("{0}개의 동일한 드라이버 파일 내용이 중복 감지되었습니다. 계속 진행하시겠습니까?",
                "{0} duplicate driver file content(s) were detected. Continue?"), duplicateFiles),
                T("중복 드라이버 확인", "Confirm duplicate drivers"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

            CaptureOfflineInventoryAsync(mntDir, true, before => {
                txtMntLog.AppendText("드라이버 기준 인벤토리: " + before.ToSummary() + "\r\n");
                txtMntLog.AppendText(before.InventoryText + "\r\n");
                if (MessageBox.Show(string.Format(T("{0}개의 INF 파일을 마운트 이미지에 추가합니다.\n기존 이미지 드라이버: {1}\n대상 마운트: {2}\n\n변경사항은 아직 커밋되지 않습니다. 올바른 이미지를 선택했습니까?",
                    "Add {0} INF file(s) to the mounted image.\nExisting image drivers: {1}\nMount target: {2}\n\nChanges are not committed yet. Is this the intended image?"),
                    infFiles.Length, before.ToSummary(), mntDir),
                    T("드라이버 주입 확인", "Confirm driver servicing"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                string args = string.Format("/Image:\"{0}\" /Add-Driver /Driver:\"{1}\" /Recurse", mntDir, dlg.SelectedPath);
                OperationRecord operation = BeginTrackedOperation("driver-service", dlg.SelectedPath, mntDir, "", "DISM");
                if (operation == null) return;
                SetOperationInventorySummary(operation.Id, true, before);
                txtMntLog.AppendText("===========================================\r\n");
                txtMntLog.AppendText(string.Format("오프라인 드라이버 주입 시작: {0}개 INF\r\n", infFiles.Length));
                RunDismAsync(args, txtMntLog, prgMnt, lblMntProgress, btnStopMnt, "드라이버 주입", elapsed => {
                    CaptureOfflineInventoryAsync(mntDir, true, after => {
                        SetOperationInventorySummary(operation.Id, false, after);
                        txtMntLog.AppendText(string.Format("성공: 드라이버 주입 완료! (소요: {0})\r\n", FormatElapsed(elapsed)));
                        txtMntLog.AppendText("드라이버 후속 인벤토리: " + after.ToSummary() + "\r\n");
                        txtMntLog.AppendText(after.InventoryText + "\r\n");
                        LogToFile("드라이버 주입 완료; before=" + before.ToSummary() + "; after=" + after.ToSummary());
                        MessageBox.Show(T("드라이버 주입이 완료되었습니다.\n변경사항은 아직 마운트에만 반영되어 있습니다. 저장 언마운트 전에 드라이버 인벤토리를 검토하세요.\n",
                            "Driver servicing completed.\nChanges are still only in the mounted image. Review the inventory before committing the mount.\n") +
                            "Before: " + before.ToSummary() + "\nAfter: " + after.ToSummary(),
                            T("드라이버 주입 완료", "Driver servicing complete"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }, error => {
                        CompleteTrackedOperation(operation.Id, "failed", elapsed, "Driver servicing completed; post-inventory failed: " + error, null);
                        MessageBox.Show(error, T("후속 인벤토리 실패", "Post-service inventory failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    });
                });
            }, error => MessageBox.Show(error, T("기준 인벤토리 실패", "Baseline inventory failed"), MessageBoxButtons.OK, MessageBoxIcon.Error));
        }

        private string ComputeFileSha256(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536)) {
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
            }
        }

        private void BtnAddPkg_Click(object sender, EventArgs e)
        {
            if (isTaskRunning) { MessageBox.Show("이미 다른 작업이 진행 중입니다.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            string mntDir = txtMntDir.Text;
            if (!Directory.Exists(mntDir)) { MessageBox.Show("유효한 마운트 폴더가 아닙니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }

            OpenFileDialog dlg = new OpenFileDialog { Filter = "Windows 업데이트 패키지 (*.msu;*.cab)|*.msu;*.cab|모든 파일 (*.*)|*.*", Multiselect = true };
            if (dlg.ShowDialog() != DialogResult.OK) return;
            string[] packages = dlg.FileNames;
            HashSet<string> packageHashes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try {
                foreach (string package in packages) {
                    string extension = Path.GetExtension(package);
                    if (!File.Exists(package) || ( !string.Equals(extension, ".cab", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(extension, ".msu", StringComparison.OrdinalIgnoreCase)) || new FileInfo(package).Length == 0) {
                        throw new InvalidDataException(T("패키지 파일이 비어 있거나 .cab/.msu 형식이 아닙니다.", "A package is empty or is not a .cab/.msu file."));
                    }
                    packageHashes.Add(ComputeFileSha256(package));
                }
            } catch (Exception ex) {
                MessageBox.Show(T("패키지 입력을 검사하지 못했습니다: ", "Could not validate package inputs: ") + ex.Message,
                    T("패키지 검사 실패", "Package validation failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (packageHashes.Count != packages.Length && MessageBox.Show(T("내용이 동일한 패키지 파일이 선택되었습니다. 중복 파일을 한 번만 주입할까요?",
                "Some selected package files have identical content. Continue and service each selected file?"),
                T("중복 패키지", "Duplicate packages"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

            CaptureOfflineInventoryAsync(mntDir, false, before => {
                txtMntLog.AppendText("패키지 기준 인벤토리: " + before.ToSummary() + "\r\n");
                txtMntLog.AppendText(before.InventoryText + "\r\n");
                if (MessageBox.Show(string.Format(T("{0}개 패키지를 마운트 이미지에 추가합니다.\n기존 이미지 패키지: {1}\n대상 마운트: {2}\n\n변경사항은 아직 커밋되지 않습니다. 계속하시겠습니까?",
                    "Add {0} package(s) to the mounted image.\nExisting image packages: {1}\nMount target: {2}\n\nChanges are not committed yet. Continue?"),
                    packages.Length, before.ToSummary(), mntDir),
                    T("패키지 주입 확인", "Confirm package servicing"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                List<string> commands = new List<string>();
                foreach (string package in packages) commands.Add("/Image:" + QuoteCommandLineArgument(mntDir) +
                    " /Add-Package /PackagePath:" + QuoteCommandLineArgument(package));
                OperationRecord operation = BeginTrackedOperation("package-service", packages[0], mntDir, "", "DISM");
                if (operation == null) return;
                SetOperationInventorySummary(operation.Id, true, before);
                txtMntLog.AppendText("===========================================\r\n");
                txtMntLog.AppendText(string.Format("오프라인 패키지 주입 시작: {0}개\r\n", packages.Length));
                RunProcessSequenceAsync("dism.exe", commands, "DISM", txtMntLog, prgMnt, lblMntProgress, btnStopMnt, "패키지 주입", elapsed => {
                    CaptureOfflineInventoryAsync(mntDir, false, after => {
                        SetOperationInventorySummary(operation.Id, false, after);
                        txtMntLog.AppendText("패키지 후속 인벤토리: " + after.ToSummary() + "\r\n");
                        txtMntLog.AppendText(after.InventoryText + "\r\n");
                        LogToFile("패키지 주입 완료; before=" + before.ToSummary() + "; after=" + after.ToSummary());
                        MessageBox.Show(T("패키지 주입이 완료되었습니다. 변경사항은 아직 마운트에만 반영되어 있습니다. 저장 언마운트 전에 패키지 인벤토리를 검토하세요.\n",
                            "Package servicing completed. Changes are still only in the mounted image. Review the package inventory before committing the mount.\n") +
                            "Before: " + before.ToSummary() + "\nAfter: " + after.ToSummary(),
                            T("패키지 주입 완료", "Package servicing complete"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }, error => {
                        CompleteTrackedOperation(operation.Id, "failed", elapsed, "Package servicing completed; post-inventory failed: " + error, null);
                        MessageBox.Show(error, T("후속 인벤토리 실패", "Post-service inventory failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    });
                });
            }, error => MessageBox.Show(error, T("기준 인벤토리 실패", "Baseline inventory failed"), MessageBoxButtons.OK, MessageBoxIcon.Error));
        }

        private void UnmountWimImage(bool commit)
        {
            if (isTaskRunning) { MessageBox.Show("이미 다른 작업이 진행 중입니다.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            string mntDir = txtMntDir.Text;
            if (!Directory.Exists(mntDir)) { MessageBox.Show("마운트 폴더가 존재하지 않습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error); return; }

            string modeName = commit ? "저장 언마운트(/Commit)" : "폐기 언마운트(/Discard)";
            if (MessageBox.Show(string.Format("{0} 를 진행하시겠습니까?\n대상 폴더: {1}", modeName, mntDir), "언마운트 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            txtMntLog.AppendText("===========================================\r\n");
            txtMntLog.AppendText(modeName + " 시작: " + mntDir + "\r\n");
            LogToFile(modeName + " 시작: " + mntDir);

            string flag = commit ? "/Commit" : "/Discard";
            string args = string.Format("/Unmount-Image /MountDir:\"{0}\" {1}", mntDir, flag);
            DateTime diagnosticSince = DateTime.Now;
            if (BeginTrackedOperation(commit ? "mount-commit" : "mount-discard", mntDir, mntDir, "", "DISM") == null) return;
            RunDismAsync(args, txtMntLog, prgMnt, lblMntProgress, btnStopMnt, modeName, elapsed => {
                txtMntLog.AppendText(string.Format("성공: {0} 완료! (소요: {1})\r\n", modeName, FormatElapsed(elapsed)));
                LogToFile(modeName + " 성공: " + mntDir);
                MessageBox.Show(modeName + " 작업이 완료되었습니다!", "성공", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }, null, (exitCode, errorMessage, processOutput) =>
                CollectUnmountFailureDetails(commit, mntDir, exitCode, errorMessage, processOutput, diagnosticSince));
        }

        private string CollectUnmountFailureDetails(bool commit, string mountDirectory, int exitCode, string errorMessage,
            string processOutput, DateTime diagnosticSince)
        {
            string mountedOutput = "";
            string mountedError = null;
            int mountedExitCode = -1;
            try {
                ProcessStartInfo psi = new ProcessStartInfo {
                    FileName = "dism.exe",
                    Arguments = "/Get-MountedWimInfo",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.Default,
                    StandardErrorEncoding = Encoding.Default,
                    CreateNoWindow = true
                };
                mountedExitCode = RunProcessAndCapture(psi, out mountedOutput, out mountedError);
            } catch (Exception ex) {
                mountedError = ex.Message;
            }

            string directoryStatus;
            try {
                if (!Directory.Exists(mountDirectory)) {
                    directoryStatus = T("폴더가 없습니다.", "Directory does not exist.");
                } else {
                    int entryCount = Directory.GetFileSystemEntries(mountDirectory).Length;
                    directoryStatus = string.Format(T("존재함, 항목 {0}개", "Exists, {0} entries"), entryCount);
                }
            } catch (Exception ex) {
                directoryStatus = T("상태를 읽지 못했습니다: ", "Could not inspect directory: ") + ex.Message;
            }

            bool isAdministrator = false;
            try {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent()) {
                    isAdministrator = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
                }
            } catch (Exception ex) {
                mountedError = string.IsNullOrEmpty(mountedError) ? ex.Message : mountedError + " | " + ex.Message;
            }

            string scratchStatus;
            if (string.IsNullOrWhiteSpace(scratchDir)) {
                scratchStatus = T("시스템 기본값(앱에서 /ScratchDir 미지정)", "System default (no app /ScratchDir configured)");
            } else {
                scratchStatus = string.Format(T("{0} (폴더 {1})", "{0} (directory {1})"),
                    scratchDir, Directory.Exists(scratchDir) ? T("존재", "exists") : T("없음; 이 앱은 DISM에 전달하지 않음", "missing; this app does not pass it to DISM"));
            }

            string logPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Logs", "DISM", "dism.log");
            string dismLogTail = ReadRecentDismLogErrors(logPath, diagnosticSince);
            return FormatUnmountFailureReport(commit, exitCode, errorMessage, processOutput,
                mountedExitCode, mountedError, mountedOutput, directoryStatus, isAdministrator, scratchStatus, logPath, dismLogTail);
        }

        private static string FormatUnmountFailureReport(bool commit, int exitCode, string errorMessage, string processOutput,
            int mountedExitCode, string mountedError, string mountedOutput, string directoryStatus, bool isAdministrator,
            string scratchStatus, string dismLogPath, string dismLogTail)
        {
            string hresult = "0x" + unchecked((uint)exitCode).ToString("X8", CultureInfo.InvariantCulture);
            StringBuilder report = new StringBuilder();
            report.AppendLine("=== DISM unmount failure diagnostics (read-only checks) ===");
            report.AppendLine("Requested operation: /" + (commit ? "Commit" : "Discard"));
            if (string.IsNullOrWhiteSpace(errorMessage)) {
                report.AppendLine("Exit code: " + exitCode.ToString(CultureInfo.InvariantCulture) + " (HRESULT " + hresult + ")");
                if (string.Equals(hresult, "0xC1420117", StringComparison.OrdinalIgnoreCase)) {
                    report.AppendLine("Interpretation: DISM says the mount directory could not be completely unmounted; this usually means an application still has files open there. The code does not identify which process or confirm the final mount state.");
                } else {
                    report.AppendLine("Interpretation: DISM's WIM unmount operation failed; this HRESULT alone does not establish a unique root cause.");
                }
            } else {
                report.AppendLine("Process exit code: unavailable (DISM could not complete normally).");
                report.AppendLine("Interpretation: the process failed before a reliable DISM exit code was returned.");
                report.AppendLine("Process error: " + errorMessage.Trim());
            }
            report.AppendLine("Administrator token: " + (isAdministrator ? "elevated" : "not elevated"));
            report.AppendLine("Configured ScratchDir: " + scratchStatus);
            report.AppendLine("Mount folder: " + directoryStatus);
            report.AppendLine("Read-only /Get-MountedWimInfo exit code: " + mountedExitCode.ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrWhiteSpace(mountedError)) report.AppendLine("Mounted-image query error: " + mountedError.Trim());
            if (!string.IsNullOrWhiteSpace(mountedOutput)) {
                report.AppendLine("Mounted-image query output:");
                report.AppendLine(mountedOutput.Trim());
            }
            string processTail = GetLastTextLines(processOutput, 30);
            if (!string.IsNullOrWhiteSpace(processTail)) {
                report.AppendLine("DISM command output (last lines):");
                report.AppendLine(processTail);
            }
            report.AppendLine("DISM log: " + dismLogPath);
            report.AppendLine("Recent DISM log errors:");
            report.AppendLine(string.IsNullOrWhiteSpace(dismLogTail) ? "(No recent error lines found or the log could not be read.)" : dismLogTail);
            report.AppendLine("Next checks: close Explorer windows, terminals whose current directory is inside the mount, editors, and other apps using mounted files; inspect dism.log and /Get-MountedWimInfo again. Antivirus, sync, backup, or indexing software can also hold files. Check Controlled folder access only if Windows Security records a Dism.exe block. Scratch-volume space/access and elevation are separate checks, not proven causes of this HRESULT.");
            report.AppendLine("Safety: the failed operation was not retried. No /Cleanup-Wim or other forced cleanup was run. Do not assume changes were committed or discarded; preserve the mount folder until status and intent are clear.");
            report.AppendLine("Commit saves mounted changes; Discard abandons them. Choose deliberately only after inspecting the current mounted-image state.");
            return report.ToString().TrimEnd();
        }

        private static string GetLastTextLines(string text, int maxLines)
        {
            if (string.IsNullOrWhiteSpace(text) || maxLines <= 0) return "";
            string[] lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            int start = Math.Max(0, lines.Length - maxLines);
            StringBuilder result = new StringBuilder();
            for (int i = start; i < lines.Length; i++) result.AppendLine(lines[i]);
            return result.ToString().TrimEnd();
        }

        private string ReadRecentDismLogErrors(string logPath, DateTime since)
        {
            try {
                if (string.IsNullOrWhiteSpace(logPath) || !File.Exists(logPath)) return "";
                Queue<string> tail = new Queue<string>();
                foreach (string line in File.ReadLines(logPath)) {
                    tail.Enqueue(line);
                    while (tail.Count > 250) tail.Dequeue();
                }
                List<string> errors = new List<string>();
                foreach (string line in tail) {
                    if (line.IndexOf("error", StringComparison.OrdinalIgnoreCase) < 0 &&
                        line.IndexOf("0xC142", StringComparison.OrdinalIgnoreCase) < 0 &&
                        line.IndexOf("HRESULT", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    Match timestamp = Regex.Match(line, @"^(\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2})");
                    DateTime loggedAt;
                    if (timestamp.Success &&
                        DateTime.TryParseExact(timestamp.Groups[1].Value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
                            DateTimeStyles.None, out loggedAt) && loggedAt < since.AddMinutes(-2)) continue;
                    errors.Add(line.Trim());
                }
                int first = Math.Max(0, errors.Count - 12);
                return string.Join(Environment.NewLine, errors.GetRange(first, errors.Count - first).ToArray());
            } catch (Exception ex) {
                return T("DISM 로그를 읽지 못했습니다: ", "Could not read DISM log: ") + ex.Message;
            }
        }

        private void StartSafeVhdxTest()
        {
            if (isTaskRunning) {
                MessageBox.Show(T("이미 다른 작업이 진행 중입니다.", "Another operation is already running."),
                    T("안내", "Info"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Form form = new Form {
                Text = T("VHDX 가상 디스크 안전 테스트", "Safe VHDX virtual-disk test"),
                Size = new Size(590, 260),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false
            };
            Label guidance = new Label {
                Location = new Point(14, 12),
                Size = new Size(548, 40),
                Text = T("새 동적 VHDX만 생성해 GPT/NTFS 초기화 및 쓰기 테스트를 합니다. 기존 파일은 덮어쓰지 않으며 물리 디스크는 선택하거나 변경하지 않습니다.",
                    "Creates a new dynamic VHDX and tests GPT/NTFS initialization and file writing. Existing files are never overwritten; no physical disk is selected or modified.")
            };
            Label pathLabel = new Label { Location = new Point(14, 65), Size = new Size(95, 22), Text = T("새 VHDX 경로:", "New VHDX path:") };
            TextBox pathBox = new TextBox {
                Location = new Point(110, 63),
                Size = new Size(355, 23),
                Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "WimSplitter-Test.vhdx")
            };
            Button browse = new Button { Location = new Point(472, 61), Size = new Size(84, 27), Text = T("찾아보기", "Browse") };
            browse.Click += (s, e) => {
                SaveFileDialog dialog = new SaveFileDialog {
                    Filter = "VHDX virtual disk (*.vhdx)|*.vhdx",
                    DefaultExt = "vhdx",
                    AddExtension = true,
                    OverwritePrompt = false,
                    FileName = Path.GetFileName(pathBox.Text)
                };
                string directory = Path.GetDirectoryName(pathBox.Text);
                if (Directory.Exists(directory)) dialog.InitialDirectory = directory;
                if (dialog.ShowDialog(form) == DialogResult.OK) pathBox.Text = dialog.FileName;
            };
            Label sizeLabel = new Label { Location = new Point(14, 103), Size = new Size(96, 22), Text = T("최대 용량 (GB):", "Max size (GB):") };
            NumericUpDown size = new NumericUpDown {
                Location = new Point(112, 101),
                Size = new Size(75, 23),
                Minimum = 1,
                Maximum = 64,
                Value = 8
            };
            Label dynamicNote = new Label {
                Location = new Point(195, 103),
                Size = new Size(360, 22),
                Text = T("동적 할당; 실제 사용량에 따라 파일이 커집니다.", "Dynamically allocated; file grows as data is written."),
                ForeColor = Color.DimGray
            };
            Label status = new Label {
                Location = new Point(14, 136),
                Size = new Size(542, 36),
                Text = T("대상은 로컬 고정 NTFS 볼륨이어야 하며 관리자 권한과 Hyper-V VHD cmdlet이 필요합니다. 성공/실패 후 VHDX 파일은 보존하고 가상 디스크는 분리합니다.",
                    "Requires a local fixed NTFS volume, administrator rights, and Hyper-V VHD cmdlets. The VHDX file is preserved and detached after success or failure.")
            };
            Button start = new Button {
                Location = new Point(340, 187),
                Size = new Size(105, 30),
                Text = T("안전 테스트", "Run test"),
                BackColor = Color.LightSkyBlue
            };
            Button close = new Button {
                Location = new Point(451, 187),
                Size = new Size(105, 30),
                Text = T("닫기", "Close"),
                DialogResult = DialogResult.Cancel
            };
            start.Click += (s, e) => {
                string fullPath;
                try {
                    fullPath = Path.GetFullPath(pathBox.Text.Trim());
                } catch (Exception ex) {
                    MessageBox.Show(T("VHDX 경로가 올바르지 않습니다: ", "The VHDX path is invalid: ") + ex.Message,
                        T("경로 오류", "Path error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                if (!string.Equals(Path.GetExtension(fullPath), ".vhdx", StringComparison.OrdinalIgnoreCase)) {
                    MessageBox.Show(T(".vhdx 확장자의 새 파일 경로를 선택하세요.", "Choose a new file path with the .vhdx extension."),
                        T("경로 오류", "Path error"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (File.Exists(fullPath) || Directory.Exists(fullPath)) {
                    MessageBox.Show(T("대상 파일 또는 폴더가 이미 있습니다. 기존 항목은 덮어쓰지 않습니다. 다른 경로를 선택하세요.",
                        "A file or directory already exists at the target. Existing items are never overwritten; choose another path."),
                        T("대상 경로 사용 중", "Target already exists"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                string parent = Path.GetDirectoryName(fullPath);
                if (string.IsNullOrEmpty(parent) || !Directory.Exists(parent)) {
                    MessageBox.Show(T("대상 폴더가 존재하지 않습니다. 먼저 기존 폴더를 선택하세요.", "The destination folder does not exist. Choose an existing folder."),
                        T("대상 폴더 확인", "Check destination"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                bool isAdministrator = false;
                try {
                    using (WindowsIdentity identity = WindowsIdentity.GetCurrent()) {
                        isAdministrator = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
                    }
                } catch (Exception ex) {
                    MessageBox.Show(T("관리자 권한을 확인할 수 없습니다: ", "Could not verify administrator rights: ") + ex.Message,
                        T("권한 확인 실패", "Permission check failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                if (!isAdministrator) {
                    MessageBox.Show(T("VHDX 연결과 가상 디스크 초기화에는 관리자 권한이 필요합니다. 앱을 관리자 권한으로 다시 실행하세요.",
                        "Administrator rights are required to attach and initialize a VHDX. Restart the app as administrator."),
                        T("관리자 권한 필요", "Administrator rights required"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                try {
                    string root = Path.GetPathRoot(fullPath);
                    DriveInfo drive = new DriveInfo(root);
                    if (!drive.IsReady || drive.DriveType != DriveType.Fixed ||
                        !drive.DriveFormat.Equals("NTFS", StringComparison.OrdinalIgnoreCase)) {
                        MessageBox.Show(T("대상은 준비된 로컬 고정 NTFS 볼륨이어야 합니다. 이동식/네트워크/다른 파일시스템 대상은 지원하지 않습니다.",
                            "The destination must be a ready local fixed NTFS volume. Removable, network, and other file-system targets are not supported."),
                            T("파일시스템 사전 점검", "File-system preflight"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    const long minimumFreeBytes = 256L * 1024L * 1024L;
                    if (drive.AvailableFreeSpace < minimumFreeBytes) {
                        MessageBox.Show(T("대상 볼륨의 여유 공간이 256 MiB 미만입니다. 공간을 확보한 뒤 다시 시도하세요.",
                            "The destination has less than 256 MiB free. Free space before retrying."),
                            T("공간 부족", "Insufficient space"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                } catch (Exception ex) {
                    MessageBox.Show(T("대상 볼륨의 파일시스템/여유 공간을 확인할 수 없습니다: ", "Could not inspect destination file system/free space: ") + ex.Message,
                        T("사전 점검 실패", "Preflight failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                string confirmation = string.Format(T(
                    "새 VHDX 안전 테스트를 시작합니다.\n\n경로: {0}\n최대 용량: {1} GB (동적)\n파일시스템: GPT + NTFS\n\n앱은 이 새 VHDX만 연결·초기화하고 테스트 파일을 쓴 뒤 분리합니다. 기존 대상 파일을 덮어쓰거나 물리 디스크를 수정하지 않습니다. 생성된 VHDX 파일은 성공/실패와 관계없이 자동 삭제하지 않습니다.\n\n계속하시겠습니까?",
                    "Start the safe VHDX test?\n\nPath: {0}\nMaximum size: {1} GB (dynamic)\nFile system: GPT + NTFS\n\nThe app attaches and initializes only this new VHDX, writes a test file, then detaches it. It will not overwrite an existing target or modify a physical disk. The created VHDX file is never automatically deleted, on success or failure.\n\nContinue?"),
                    fullPath, (int)size.Value);
                if (MessageBox.Show(confirmation, T("VHDX 테스트 확인", "Confirm VHDX test"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

                pathBox.Enabled = false;
                browse.Enabled = false;
                size.Enabled = false;
                start.Enabled = false;
                close.Enabled = false;
                status.Text = T("새 가상 디스크를 만들고 검사 중입니다. 안전을 위해 진행 중 취소는 사용할 수 없습니다.", "Creating and testing the new virtual disk. Cancellation is disabled during disk operations for safety.");
                SetTaskRunningState(true, null);
                StartAnimation(prgMnt, lblMntProgress, "VHDX 안전 테스트");
                txtMntLog.AppendText(T("VHDX 안전 테스트 시작: ", "Safe VHDX test started: ") + fullPath + "\r\n");
                LogToFile("VHDX 안전 테스트 시작: " + fullPath);
                ThreadPool.QueueUserWorkItem(stateValue => {
                    string output;
                    string processError;
                    int exitCode;
                    try {
                        exitCode = RunVhdxPowerShellScript(BuildVhdxTestScript(fullPath, (int)size.Value), out output, out processError);
                    } catch (Exception ex) {
                        exitCode = -1;
                        output = "";
                        processError = ex.Message;
                    }
                    SafeUiInvoke(() => {
                        StopAnimation(prgMnt, lblMntProgress);
                        SetTaskRunningState(false, null);
                        close.Enabled = true;
                        pathBox.Enabled = true;
                        browse.Enabled = true;
                        size.Enabled = true;
                        string readyLine = null;
                        foreach (string line in (output ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) {
                            if (line.StartsWith("READY|", StringComparison.Ordinal)) {
                                readyLine = line;
                                break;
                            }
                        }
                        if (exitCode == 0 && !string.IsNullOrEmpty(readyLine)) {
                            string[] parts = readyLine.Split('|');
                            string resultDetails = parts.Length > 1 ? string.Join(" | ", parts, 1, parts.Length - 1) : "";
                            status.Text = T("완료: GPT/NTFS 가상 디스크와 테스트 파일을 확인하고 분리했습니다. VHDX 파일은 보존되었습니다.",
                                "Complete: GPT/NTFS virtual disk and test file verified and detached. The VHDX file was preserved.");
                            txtMntLog.AppendText(string.Format(T("VHDX 테스트 성공: {0}\r\n결과: {1}\r\n", "VHDX test succeeded: {0}\r\nResult: {1}\r\n"),
                                fullPath, resultDetails));
                            LogToFile("VHDX 안전 테스트 성공: " + fullPath);
                            MessageBox.Show(string.Format(T("가상 디스크 테스트가 완료되었습니다.\n\nVHDX: {0}\n용량: {1} GB (동적)\n결과: GPT / NTFS / 테스트 파일 쓰기 확인 후 분리\n\n새 VHDX 파일은 보존되었습니다. 필요 시 디스크 관리에서 수동 연결해 확인하세요.",
                                "The virtual-disk test completed.\n\nVHDX: {0}\nCapacity: {1} GB (dynamic)\nResult: GPT / NTFS / test-file write verified, then detached\n\nThe new VHDX file was preserved. Attach it manually in Disk Management if you want to inspect it."),
                                fullPath, (int)size.Value),
                                T("VHDX 테스트 완료", "VHDX test complete"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                        } else {
                            status.Text = T("테스트 실패. 생성되었을 수 있는 VHDX 파일은 보존했습니다. 로그에서 분리 상태와 오류를 확인하세요.",
                                "Test failed. Any VHDX file created is preserved. Review the log for detach status and error details.");
                            txtMntLog.AppendText(T("VHDX 테스트 실패 (ExitCode: ", "VHDX test failed (ExitCode: ") + exitCode + ")\r\n");
                            LogToFile("VHDX 안전 테스트 실패: " + fullPath + " (ExitCode " + exitCode + ")");
                            MessageBox.Show(T("VHDX 테스트에 실패했습니다. 로그를 확인하세요. 기존 파일은 덮어쓰지 않았으며, 생성된 VHDX를 자동 삭제하지 않았습니다.",
                                "The VHDX test failed. Review the log. No existing file was overwritten, and any VHDX created was not automatically deleted."),
                                T("VHDX 테스트 실패", "VHDX test failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                        if (!string.IsNullOrWhiteSpace(output)) txtMntLog.AppendText(output.TrimEnd() + "\r\n");
                        if (!string.IsNullOrWhiteSpace(processError)) txtMntLog.AppendText(processError.TrimEnd() + "\r\n");
                    });
                });
            };
            form.Controls.Add(guidance);
            form.Controls.Add(pathLabel);
            form.Controls.Add(pathBox);
            form.Controls.Add(browse);
            form.Controls.Add(sizeLabel);
            form.Controls.Add(size);
            form.Controls.Add(dynamicNote);
            form.Controls.Add(status);
            form.Controls.Add(start);
            form.Controls.Add(close);
            form.CancelButton = close;
            form.FormClosing += (s, e) => {
                if (!close.Enabled) e.Cancel = true;
            };
            ApplyThemeToForm(form);
            form.ShowDialog(this);
        }

        private static string BuildVhdxTestScript(string path, int sizeGb)
        {
            string quotedPath = "'" + (path ?? "").Replace("'", "''") + "'";
            return string.Format(CultureInfo.InvariantCulture,
                "$ErrorActionPreference = 'Stop'\n" +
                "$path = {0}\n" +
                "$sizeBytes = {1} * 1GB\n" +
                "$attached = $false\n" +
                "$disk = $null\n" +
                "try {{\n" +
                "  if (Test-Path -LiteralPath $path) {{ throw 'Target path already exists; refusing to overwrite.' }}\n" +
                "  if (-not (Get-Command New-VHD -ErrorAction SilentlyContinue) -or -not (Get-Command Mount-VHD -ErrorAction SilentlyContinue)) {{ throw 'Hyper-V VHD cmdlets are unavailable.' }}\n" +
                "  New-VHD -Path $path -Dynamic -SizeBytes $sizeBytes -ErrorAction Stop | Out-Null\n" +
                "  $attached = $true\n" +
                "  Mount-VHD -Path $path -ErrorAction Stop\n" +
                "  $image = Get-DiskImage -ImagePath $path -ErrorAction Stop\n" +
                "  if (-not $image.Attached) {{ throw 'The new VHDX did not attach.' }}\n" +
                "  $disk = Get-Disk -Number $image.Number -ErrorAction Stop\n" +
                "  if ($disk.IsBoot -or $disk.IsSystem) {{ throw 'Safety check failed: VHDX was reported as a boot or system disk.' }}\n" +
                "  if ($disk.BusType.ToString() -ne 'File Backed Virtual') {{ throw ('Safety check failed: unexpected bus type ' + $disk.BusType) }}\n" +
                "  if ($disk.PartitionStyle -ne 'RAW') {{ throw 'Safety check failed: new virtual disk is not RAW.' }}\n" +
                "  if ($disk.IsOffline) {{ Set-Disk -Number $disk.Number -IsOffline $false -ErrorAction Stop; $disk = Get-Disk -Number $disk.Number -ErrorAction Stop }}\n" +
                "  $disk = Initialize-Disk -Number $disk.Number -PartitionStyle GPT -PassThru -ErrorAction Stop\n" +
                "  $partition = New-Partition -DiskNumber $disk.Number -UseMaximumSize -AssignDriveLetter -ErrorAction Stop\n" +
                "  Format-Volume -Partition $partition -FileSystem NTFS -NewFileSystemLabel 'WimSplitterTest' -Force -Confirm:$false -ErrorAction Stop | Out-Null\n" +
                "  if (-not $partition.DriveLetter) {{ throw 'The new test volume did not receive a drive letter.' }}\n" +
                "  $marker = [IO.Path]::Combine(($partition.DriveLetter + ':\\'), 'WimSplitter-VHDX-Test.txt')\n" +
                "  [IO.File]::WriteAllText($marker, 'WimSplitter isolated VHDX test completed.')\n" +
                "  $diskNumber = $disk.Number\n" +
                "  Dismount-VHD -Path $path -ErrorAction Stop\n" +
                "  if ((Get-DiskImage -ImagePath $path -ErrorAction Stop).Attached) {{ throw 'The VHDX remained attached after the detach request.' }}\n" +
                "  $attached = $false\n" +
                "  Write-Output ('READY|' + $diskNumber + '|' + $partition.DriveLetter + '|GPT|NTFS|DETACHED')\n" +
                "  exit 0\n" +
                "}} catch {{\n" +
                "  $failure = $_.Exception.Message\n" +
                "  $cleanup = 'No attached VHDX cleanup was required.'\n" +
                "  if ($attached) {{\n" +
                "    try {{\n" +
                "      $image = Get-DiskImage -ImagePath $path -ErrorAction Stop\n" +
                "      if ($image.Attached) {{\n" +
                "        $cleanupDisk = Get-Disk -Number $image.Number -ErrorAction Stop\n" +
                "        if (-not $cleanupDisk.IsBoot -and -not $cleanupDisk.IsSystem -and $cleanupDisk.BusType.ToString() -eq 'File Backed Virtual') {{ Dismount-VHD -Path $path -ErrorAction Stop; $cleanup = 'Created VHDX safely detached; file preserved.' }}\n" +
                "        else {{ $cleanup = 'Could not verify a non-system file-backed virtual disk; it was not detached automatically.' }}\n" +
                "      }} else {{ $cleanup = 'Created VHDX was already detached; file preserved.' }}\n" +
                "    }} catch {{ $cleanup = ('Automatic detach failed: ' + $_.Exception.Message + '. The VHDX file was preserved.') }}\n" +
                "  }}\n" +
                "  Write-Output ('ERROR|' + $failure)\n" +
                "  Write-Output ('CLEANUP|' + $cleanup)\n" +
                "  exit 1\n" +
                "}}\n",
                quotedPath, (long)sizeGb);
        }

        private int RunVhdxPowerShellScript(string script, out string output, out string error)
        {
            ProcessStartInfo psi = new ProcessStartInfo {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -NonInteractive -EncodedCommand " +
                    Convert.ToBase64String(Encoding.Unicode.GetBytes(script)),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.Default,
                StandardErrorEncoding = Encoding.Default,
                CreateNoWindow = true
            };
            return RunProcessAndCapture(psi, out output, out error);
        }

        private void BtnFat32Format_Click(object sender, EventArgs e)
        {
            if (isTaskRunning) { MessageBox.Show("다른 작업이 진행 중일 때는 실행할 수 없습니다.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }

            List<DriveInfo> usbList = new List<DriveInfo>();
            foreach (DriveInfo d in DriveInfo.GetDrives()) {
                if (d.DriveType == DriveType.Removable && d.IsReady) usbList.Add(d);
            }
            if (usbList.Count == 0) {
                MessageBox.Show("연결된 이동식 USB 드라이브가 없습니다.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Form fmtForm = new Form {
                Text = "USB FAT32 포맷 & 부팅 섹터 도우미",
                Size = new Size(430, 230),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false
            };

            Label lblSel = new Label { Location = new Point(15, 16), Size = new Size(390, 20), Text = "포맷할 이동식 USB 드라이브 선택 (모든 데이터가 삭제됩니다!):" };
            ComboBox cmbUsb = new ComboBox { Location = new Point(15, 40), Size = new Size(385, 24), DropDownStyle = ComboBoxStyle.DropDownList };
            foreach (DriveInfo d in usbList) {
                double gb = (double)d.TotalSize / (1024L * 1024L * 1024L);
                cmbUsb.Items.Add(string.Format("{0} [{1}] ({2}, {3:N1} GB)", d.Name, string.IsNullOrEmpty(d.VolumeLabel) ? "이름없음" : d.VolumeLabel, d.DriveFormat, gb));
            }
            cmbUsb.SelectedIndex = 0;

            Label lblConf = new Label { Location = new Point(15, 76), Size = new Size(250, 22), Text = "안전을 위해 드라이브 문자(예: E)를 입력:" };
            TextBox txtConf = new TextBox { Location = new Point(270, 74), Size = new Size(50, 23), Text = "" };
            CheckBox chkBootsect = new CheckBox { Location = new Point(15, 108), Size = new Size(385, 22), Text = "포맷 후 bootsect.exe /nt60 부팅 섹터 적용 (있는 경우)", Checked = true };

            Button btnRunFmt = new Button { Location = new Point(15, 142), Size = new Size(385, 34), Text = "FAT32 포맷 실행", BackColor = Color.LightCoral };
            btnRunFmt.Click += (s2, e2) => {
                DriveInfo target = usbList[cmbUsb.SelectedIndex];
                string letter = target.Name.Substring(0, 1);
                if (!txtConf.Text.Trim().Equals(letter, StringComparison.OrdinalIgnoreCase)) {
                    MessageBox.Show("입력한 드라이브 문자가 선택한 USB(" + letter + ":)와 일치하지 않습니다.", "확인 실패", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                bool isOver32GB = target.TotalSize > (32L * 1024L * 1024L * 1024L);
                if (isOver32GB) {
                    if (MessageBox.Show(string.Format("{0}: 드라이브는 32GB를 초과합니다.\nWindows 기본 FAT32 제한(32GB)을 우회하기 위해 diskpart로 32GB FAT32 파티션을 새로 생성하고 포맷합니다.\n(드라이브의 모든 파티션과 데이터가 삭제됩니다!)\n\n진행하시겠습니까?", letter),
                        "대용량 USB FAT32 구성", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                }
                bool applyBoot = chkBootsect.Checked;
                fmtForm.Close();
                SetTaskRunningState(true, null);
                StartAnimation(prgMnt, lblMntProgress, "USB FAT32 포맷");
                txtMntLog.AppendText(string.Format("USB FAT32 포맷 시작: {0}:\\ (기존 데이터 삭제)\r\n", letter));
                LogToFile("USB FAT32 포맷 시작: " + letter + ":");

                ThreadPool.QueueUserWorkItem(st => {
                    string outLog = "";
                    int ec = -1;
                    try {
                        if (isOver32GB) {
                            ProcessStartInfo psiDisk = new ProcessStartInfo {
                                FileName = "powershell.exe",
                                Arguments = string.Format("-NoProfile -ExecutionPolicy Bypass -Command \"(Get-Partition -DriveLetter '{0}' | Select-Object -First 1).DiskNumber\"", letter),
                                UseShellExecute = false,
                                RedirectStandardOutput = true,
                                CreateNoWindow = true
                            };
                            string diskNumStr = "";
                            using (Process pd = Process.Start(psiDisk)) {
                                diskNumStr = pd.StandardOutput.ReadToEnd().Trim();
                                pd.WaitForExit();
                            }
                            int diskNum;
                            if (!int.TryParse(diskNumStr, out diskNum)) {
                                outLog = "디스크 번호를 조회할 수 없습니다: " + diskNumStr;
                            } else {
                                string dpScript = Path.Combine(Path.GetTempPath(), "wims_dp_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".txt");
                                File.WriteAllText(dpScript, string.Format("select disk {0}\r\nclean\r\ncreate partition primary size=32000\r\nformat fs=fat32 quick label=\"WINUSB\"\r\nactive\r\nassign letter={1}\r\nexit\r\n", diskNum, letter), Encoding.ASCII);
                                ProcessStartInfo psiDp = new ProcessStartInfo {
                                    FileName = Path.Combine(Environment.SystemDirectory, "diskpart.exe"),
                                    Arguments = "/s \"" + dpScript + "\"",
                                    UseShellExecute = false,
                                    RedirectStandardOutput = true,
                                    RedirectStandardError = true,
                                    CreateNoWindow = true
                                };
                                using (Process p = Process.Start(psiDp)) {
                                    outLog = p.StandardOutput.ReadToEnd() + "\r\n" + p.StandardError.ReadToEnd();
                                    p.WaitForExit();
                                    ec = p.ExitCode;
                                }
                                try { File.Delete(dpScript); } catch { }
                            }
                        } else {
                            string ps = string.Format("Format-Volume -DriveLetter '{0}' -FileSystem FAT32 -NewFileSystemLabel 'WINUSB' -Confirm:$false -Force", letter);
                            ProcessStartInfo psi = new ProcessStartInfo {
                                FileName = "powershell.exe",
                                Arguments = "-NoProfile -ExecutionPolicy Bypass -Command \"" + ps + "\"",
                                UseShellExecute = false,
                                RedirectStandardOutput = true,
                                RedirectStandardError = true,
                                CreateNoWindow = true
                            };
                            using (Process p = Process.Start(psi)) {
                                outLog = p.StandardOutput.ReadToEnd() + "\r\n" + p.StandardError.ReadToEnd();
                                p.WaitForExit();
                                ec = p.ExitCode;
                            }
                        }
                        if (ec == 0 && applyBoot) {
                            string bootsect = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "bootsect.exe");
                            if (File.Exists(bootsect)) {
                                ProcessStartInfo psiB = new ProcessStartInfo {
                                    FileName = bootsect,
                                    Arguments = "/nt60 " + letter + ": /force /mbr",
                                    UseShellExecute = false,
                                    RedirectStandardOutput = true,
                                    CreateNoWindow = true
                                };
                                using (Process pb = Process.Start(psiB)) {
                                    outLog += "\r\n" + pb.StandardOutput.ReadToEnd();
                                    pb.WaitForExit();
                                }
                            }
                        }
                    } catch (Exception ex) {
                        outLog = ex.Message;
                    }
                    this.BeginInvoke((MethodInvoker)delegate {
                        StopAnimation(prgMnt, lblMntProgress);
                        SetTaskRunningState(false, null);
                        txtMntLog.AppendText(outLog + "\r\n");
                        if (ec == 0) {
                            LogToFile("USB FAT32 포맷 성공: " + letter + ":");
                            MessageBox.Show(letter + ": 드라이브 FAT32 포맷이 완료되었습니다!", "성공", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        } else {
                            LogToFile("USB FAT32 포맷 실패: " + letter + ":");
                            MessageBox.Show("포맷 중 오류가 발생했습니다. (32GB 초과 드라이브는 Windows 기본 FAT32 제한이 있을 수 있습니다)\n로그를 확인하세요.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    });
                });
            };

            fmtForm.Controls.Add(lblSel); fmtForm.Controls.Add(cmbUsb);
            fmtForm.Controls.Add(lblConf); fmtForm.Controls.Add(txtConf);
            fmtForm.Controls.Add(chkBootsect); fmtForm.Controls.Add(btnRunFmt);
            ApplyThemeToForm(fmtForm);
            fmtForm.ShowDialog(this);
        }

        private void BtnMakeIso_Click(object sender, EventArgs e)
        {
            if (isTaskRunning) { MessageBox.Show("다른 작업이 진행 중일 때는 실행할 수 없습니다.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }

            string[] adkPaths = new[] {
                @"C:\Program Files (x86)\Windows Kits\10\Assessment and Deployment Kit\Deployment Tools\amd64\Oscdimg\oscdimg.exe",
                @"C:\Program Files (x86)\Windows Kits\10\Assessment and Deployment Kit\Deployment Tools\x86\Oscdimg\oscdimg.exe"
            };
            string oscdimg = null;
            foreach (string p in adkPaths) { if (File.Exists(p)) { oscdimg = p; break; } }
            if (oscdimg == null) {
                if (MessageBox.Show("Windows ADK의 oscdimg.exe를 기본 경로에서 찾지 못했습니다.\noscdimg.exe 위치를 직접 지정하시겠습니까?", "oscdimg.exe 찾기", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                OpenFileDialog fd = new OpenFileDialog { Filter = "oscdimg.exe|oscdimg.exe|실행 파일 (*.exe)|*.exe" };
                if (fd.ShowDialog() != DialogResult.OK) return;
                oscdimg = fd.FileName;
            }

            FolderBrowserDialog srcDlg = new FolderBrowserDialog { Description = "ISO로 패키징할 Windows 설치 원본 폴더를 선택하세요." };
            if (srcDlg.ShowDialog() != DialogResult.OK) return;
            string srcDir = srcDlg.SelectedPath;

            SaveFileDialog outDlg = new SaveFileDialog { Filter = "ISO 이미지 (*.iso)|*.iso", FileName = "Windows_Custom.iso" };
            if (outDlg.ShowDialog() != DialogResult.OK) return;
            string outIso = outDlg.FileName;

            string etfs = Path.Combine(srcDir, @"boot\etfsboot.com");
            string efisys = Path.Combine(srcDir, @"efi\microsoft\boot\efisys.bin");
            string args;
            if (File.Exists(etfs) && File.Exists(efisys)) {
                args = string.Format("-m -o -u2 -udfver102 -bootdata:2#p0,e,b\"{0}\"#pEF,e,b\"{1}\" \"{2}\" \"{3}\"", etfs, efisys, srcDir, outIso);
            } else {
                args = string.Format("-m -o -u2 -udfver102 \"{0}\" \"{1}\"", srcDir, outIso);
            }

            SetTaskRunningState(true, null);
            StartAnimation(prgMnt, lblMntProgress, "부팅 ISO 생성");
            txtMntLog.AppendText("===========================================\r\n");
            txtMntLog.AppendText("oscdimg.exe ISO 생성 시작: " + outIso + "\r\n");
            LogToFile("부팅 ISO 생성 시작: " + outIso);

            ThreadPool.QueueUserWorkItem(st => {
                string outStr = "";
                int ec = -1;
                try {
                    ProcessStartInfo psi = new ProcessStartInfo {
                        FileName = oscdimg,
                        Arguments = args,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    };
                    using (Process p = Process.Start(psi)) {
                        outStr = p.StandardOutput.ReadToEnd() + "\r\n" + p.StandardError.ReadToEnd();
                        p.WaitForExit();
                        ec = p.ExitCode;
                    }
                } catch (Exception ex) {
                    outStr = ex.Message;
                }
                this.BeginInvoke((MethodInvoker)delegate {
                    StopAnimation(prgMnt, lblMntProgress);
                    SetTaskRunningState(false, null);
                    txtMntLog.AppendText(outStr + "\r\n");
                    if (ec == 0) {
                        LogToFile("부팅 ISO 생성 성공: " + outIso);
                        MessageBox.Show("부팅 ISO 이미지 생성이 완료되었습니다!\n경로: " + outIso, "성공", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    } else {
                        LogToFile("부팅 ISO 생성 실패: " + outIso);
                        MessageBox.Show("ISO 생성 중 오류가 발생했습니다. 로그를 확인하세요.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                });
            });
        }

        private void BtnHistory_Click(object sender, EventArgs e)
        {
            string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "WimSplitter.log");
            Form histForm = new Form {
                Text = T("작업 내역 및 기록", "Operation history"),
                Size = new Size(1120, 500),
                StartPosition = FormStartPosition.CenterParent
            };

            Panel topBar = new Panel { Dock = DockStyle.Top, Height = 38 };
            Label lblSearch = new Label { Location = new Point(10, 10), Size = new Size(55, 20), Text = T("검색:", "Search:") };
            TextBox txtSearch = new TextBox { Location = new Point(62, 7), Size = new Size(230, 23) };
            ComboBox cmbState = new ComboBox { Location = new Point(300, 7), Size = new Size(115, 23), DropDownStyle = ComboBoxStyle.DropDownList };
            cmbState.Items.AddRange(new object[] { T("모든 상태", "All states"), "queued", "running", "succeeded", "failed", "cancelled", "interrupted" });
            cmbState.SelectedIndex = 0;
            Button btnRefresh = new Button { Location = new Point(425, 6), Size = new Size(90, 26), Text = T("새로고침", "Refresh") };
            Button btnResume = new Button { Location = new Point(520, 6), Size = new Size(115, 26), Text = T("입력 복원", "Restore inputs"), Enabled = false };
            Button btnClearHist = new Button { Location = new Point(640, 6), Size = new Size(145, 26), Text = T("기존 로그 비우기", "Clear legacy log") };
            Label lblHistoryTip = new Label { Location = new Point(795, 10), Size = new Size(300, 20), Text = T("행 선택 후 입력 복원 · 더블클릭으로 인벤토리", "Select to restore inputs · double-click for inventory") };
            topBar.Controls.Add(lblSearch); topBar.Controls.Add(txtSearch);
            topBar.Controls.Add(cmbState); topBar.Controls.Add(btnRefresh); topBar.Controls.Add(btnResume); topBar.Controls.Add(btnClearHist); topBar.Controls.Add(lblHistoryTip);

            ListView lv = new ListView {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true
            };
            lv.Columns.Add(T("시작(UTC)", "Started (UTC)"), 145);
            lv.Columns.Add(T("작업", "Operation"), 90);
            lv.Columns.Add(T("상태", "State"), 85);
            lv.Columns.Add(T("소요", "Elapsed"), 85);
            lv.Columns.Add("Index", 55);
            lv.Columns.Add(T("엔진", "Engine"), 75);
            lv.Columns.Add(T("원본 식별자", "Source token"), 110);
            lv.Columns.Add(T("대상 식별자", "Target token"), 110);
            lv.Columns.Add("SHA-256", 230);

            Action loadHistory = () => {
                lv.Items.Clear();
                string filter = txtSearch.Text.Trim();
                string stateFilter = cmbState.SelectedIndex <= 0 ? "" : Convert.ToString(cmbState.SelectedItem, CultureInfo.InvariantCulture);
                foreach (OperationRecord record in localData.Operations.OrderByDescending(item => item.StartedUtc ?? "")) {
                    if (!string.IsNullOrEmpty(stateFilter) && !string.Equals(record.State, stateFilter, StringComparison.OrdinalIgnoreCase)) continue;
                    string elapsed = record.ElapsedMilliseconds > 0
                        ? FormatElapsed(TimeSpan.FromMilliseconds(record.ElapsedMilliseconds))
                        : "";
                    string[] columns = new[] {
                        record.StartedUtc ?? "", record.Operation ?? "", record.State ?? "", elapsed,
                        record.Index ?? "", record.Engine ?? "", record.SourceSummary ?? "", record.TargetSummary ?? "",
                        record.Sha256 ?? ""
                    };
                    if (!string.IsNullOrEmpty(filter) && !string.Join(" ", columns).IndexOf(filter, StringComparison.OrdinalIgnoreCase).Equals(-1)) {
                        ListViewItem item = new ListViewItem(columns);
                        item.Tag = record.Id;
                        lv.Items.Add(item);
                    } else if (string.IsNullOrEmpty(filter)) {
                        ListViewItem item = new ListViewItem(columns);
                        item.Tag = record.Id;
                        lv.Items.Add(item);
                    }
                }
                if (File.Exists(logPath)) {
                    string[] lines = File.ReadAllLines(logPath, Encoding.UTF8);
                    for (int i = lines.Length - 1; i >= 0; i--) {
                        string line = lines[i].Trim();
                        if (string.IsNullOrEmpty(line)) continue;
                        Match match = Regex.Match(line, @"^\[([^\]]+)\]\s*(.+)$");
                        string date = match.Success ? match.Groups[1].Value : "-";
                        string detail = match.Success ? match.Groups[2].Value : line;
                        if (!string.IsNullOrEmpty(filter) && line.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        ListViewItem legacy = new ListViewItem(new[] {
                            date, "legacy log", "", "", "", "", detail, "", ""
                        });
                        lv.Items.Add(legacy);
                    }
                }
            };

            txtSearch.TextChanged += (s2, e2) => loadHistory();
            cmbState.SelectedIndexChanged += (s2, e2) => loadHistory();
            btnRefresh.Click += (s2, e2) => loadHistory();
            lv.SelectedIndexChanged += (s2, e2) => btnResume.Enabled = lv.SelectedItems.Count == 1;
            btnResume.Click += (s2, e2) => {
                if (lv.SelectedItems.Count != 1) return;
                string id = Convert.ToString(lv.SelectedItems[0].Tag, CultureInfo.InvariantCulture);
                OperationRecord selected = localData.Operations.FirstOrDefault(item => string.Equals(item.Id, id, StringComparison.Ordinal));
                if (selected != null) ResumeQueuedOperation(selected);
            };
            lv.DoubleClick += (s2, e2) => {
                if (lv.SelectedItems.Count != 1) return;
                string id = Convert.ToString(lv.SelectedItems[0].Tag, CultureInfo.InvariantCulture);
                OperationRecord selected = localData.Operations.FirstOrDefault(item => string.Equals(item.Id, id, StringComparison.Ordinal));
                if (selected == null) return;
                if (string.IsNullOrEmpty(selected.BeforeInventoryDetailsProtected) &&
                    string.IsNullOrEmpty(selected.AfterInventoryDetailsProtected)) return;
                try {
                    string before = UnprotectLocalPathContent(selected.BeforeInventoryDetailsProtected);
                    string after = UnprotectLocalPathContent(selected.AfterInventoryDetailsProtected);
                    if (string.IsNullOrWhiteSpace(before) && string.IsNullOrWhiteSpace(after)) return;
                    MessageBox.Show(T("주입 전 인벤토리:\n", "Before inventory:\n") + before +
                        T("\n\n주입 후 인벤토리:\n", "\n\nAfter inventory:\n") + after,
                        T("서비스 작업 인벤토리", "Servicing inventory"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                } catch (Exception ex) {
                    MessageBox.Show(T("저장된 서비스 인벤토리를 현재 사용자로 복호화하지 못했습니다: ", "Could not decrypt saved servicing inventory for the current user: ") +
                        SanitizePersistentText(ex.Message), T("인벤토리 읽기 실패", "Could not read inventory"),
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            btnClearHist.Click += (s2, e2) => {
                if (MessageBox.Show(T("기존 WimSplitter.log 파일을 비우시겠습니까? 구조화된 작업 기록은 유지됩니다.", "Clear the legacy WimSplitter.log file? Structured operation history will be retained."),
                    T("로그 비우기", "Clear log"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes) {
                    try { if (File.Exists(logPath)) File.WriteAllText(logPath, "", Encoding.UTF8); } catch { }
                    loadHistory();
                }
            };

            histForm.Controls.Add(lv);
            histForm.Controls.Add(topBar);
            ApplyThemeToForm(histForm);
            loadHistory();
            histForm.ShowDialog(this);
        }

        private void BtnCompareWim_Click(object sender, EventArgs e)
        {
            Form cmpForm = new Form {
                Text = T("두 WIM/ESD 이미지 비교기", "Compare Two WIM/ESD Images"),
                Size = new Size(650, 470),
                StartPosition = FormStartPosition.CenterParent
            };

            Panel topPanel = new Panel { Dock = DockStyle.Top, Height = 108 };
            Label lA = new Label { Location = new Point(12, 14), Size = new Size(70, 22), Text = "Image A:" };
            TextBox tA = new TextBox { Location = new Point(85, 12), Size = new Size(445, 23), Text = File.Exists(txtFile.Text) ? txtFile.Text : "" };
            Button bA = new Button { Location = new Point(536, 10), Size = new Size(85, 26), Text = T("찾기", "Browse") };
            bA.Click += (s2, e2) => {
                OpenFileDialog d = new OpenFileDialog { Filter = "WIM/ESD (*.wim;*.esd)|*.wim;*.esd|All (*.*)|*.*" };
                if (d.ShowDialog() == DialogResult.OK) tA.Text = d.FileName;
            };

            Label lB = new Label { Location = new Point(12, 46), Size = new Size(70, 22), Text = "Image B:" };
            TextBox tB = new TextBox { Location = new Point(85, 44), Size = new Size(445, 23), Text = "" };
            Button bB = new Button { Location = new Point(536, 42), Size = new Size(85, 26), Text = T("찾기", "Browse") };
            bB.Click += (s2, e2) => {
                OpenFileDialog d = new OpenFileDialog { Filter = "WIM/ESD (*.wim;*.esd)|*.wim;*.esd|All (*.*)|*.*" };
                if (d.ShowDialog() == DialogResult.OK) tB.Text = d.FileName;
            };

            Button bRunCmp = new Button { Location = new Point(12, 74), Size = new Size(609, 28), Text = T("비교 실행", "Compare Images"), BackColor = Color.LightSkyBlue };
            topPanel.Controls.Add(lA); topPanel.Controls.Add(tA); topPanel.Controls.Add(bA);
            topPanel.Controls.Add(lB); topPanel.Controls.Add(tB); topPanel.Controls.Add(bB);
            topPanel.Controls.Add(bRunCmp);

            TextBox txtRes = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, Font = new Font("굴림체", 9) };

            bRunCmp.Click += (s2, e2) => {
                if (!File.Exists(tA.Text) || !File.Exists(tB.Text)) {
                    MessageBox.Show(T("비교할 두 이미지 파일을 모두 선택하세요.", "Please select both Image A and Image B."), T("오류", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                bRunCmp.Enabled = false;
                txtRes.Text = T("비교 정보 조회 중...", "Querying image info...");
                string pathA = tA.Text;
                string pathB = tB.Text;
                ThreadPool.QueueUserWorkItem(st => {
                    Func<string, string> getInfo = p => {
                        ProcessStartInfo psi = new ProcessStartInfo {
                            FileName = "dism.exe",
                            Arguments = string.Format("/Get-WimInfo /WimFile:\"{0}\"", p),
                            UseShellExecute = false,
                            RedirectStandardOutput = true,
                            StandardOutputEncoding = Encoding.Default,
                            CreateNoWindow = true
                        };
                        using (Process pr = Process.Start(psi)) {
                            string o = pr.StandardOutput.ReadToEnd();
                            pr.WaitForExit();
                            return o;
                        }
                    };
                    double mbA = (double)new FileInfo(pathA).Length / (1024 * 1024);
                    double mbB = (double)new FileInfo(pathB).Length / (1024 * 1024);
                    string infoA = getInfo(pathA);
                    string infoB = getInfo(pathB);
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("=== 파일 크기 비교 ===");
                    sb.AppendLine(string.Format("Image A: {0:N1} MB ({1})", mbA, pathA));
                    sb.AppendLine(string.Format("Image B: {0:N1} MB ({1})", mbB, pathB));
                    sb.AppendLine(string.Format("크기 차이 (B - A): {0:+0.0;-0.0;0.0} MB", mbB - mbA));
                    sb.AppendLine("");
                    sb.AppendLine("=== Image A 상세 ===");
                    sb.AppendLine(infoA);
                    sb.AppendLine("=== Image B 상세 ===");
                    sb.AppendLine(infoB);
                    SafeUiInvoke(() => {
                        if (cmpForm.IsDisposed) return;
                        bRunCmp.Enabled = true;
                        txtRes.Text = sb.ToString();
                    });
                });
            };

            cmpForm.Controls.Add(txtRes);
            cmpForm.Controls.Add(topPanel);
            ApplyThemeToForm(cmpForm);
            cmpForm.ShowDialog(this);
        }

        private void BtnBatchQueue_Click(object sender, EventArgs e)
        {
            if (isTaskRunning) { MessageBox.Show(T("이미 다른 작업이 진행 중입니다.", "Another task is already running."), T("안내", "Info"), MessageBoxButtons.OK, MessageBoxIcon.Information); return; }

            Form qForm = new Form {
                Text = T("다중 이미지 일괄 처리 대기열 (Batch Queue)", "Batch Image Processing Queue"),
                Size = new Size(560, 380),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false
            };

            ListBox lbFiles = new ListBox { Location = new Point(15, 15), Size = new Size(515, 190), HorizontalScrollbar = true };
            Button bAdd = new Button { Location = new Point(15, 212), Size = new Size(125, 28), Text = T("파일 추가...", "Add Files...") };
            Button bRem = new Button { Location = new Point(146, 212), Size = new Size(95, 28), Text = T("선택 제거", "Remove") };
            ComboBox cMode = new ComboBox { Location = new Point(250, 214), Size = new Size(280, 24), DropDownStyle = ComboBoxStyle.DropDownList };
            cMode.Items.AddRange(new object[] {
                T("WIM ➔ ESD 일괄 고압축 변환", "Batch WIM ➔ ESD (Recovery)"),
                T("ESD ➔ WIM 일괄 편집용 변환", "Batch ESD ➔ WIM (Max)"),
                T("4000MB FAT32 일괄 분할", "Batch 4000MB FAT32 Split")
            });
            cMode.SelectedIndex = 0;

            bAdd.Click += (s2, e2) => {
                OpenFileDialog d = new OpenFileDialog { Filter = "WIM/ESD (*.wim;*.esd)|*.wim;*.esd", Multiselect = true };
                if (d.ShowDialog() == DialogResult.OK) {
                    foreach (string f in d.FileNames) {
                        if (!lbFiles.Items.Contains(f)) lbFiles.Items.Add(f);
                    }
                }
            };
            bRem.Click += (s2, e2) => {
                if (lbFiles.SelectedIndex >= 0) lbFiles.Items.RemoveAt(lbFiles.SelectedIndex);
            };

            Label lStatus = new Label { Location = new Point(15, 250), Size = new Size(515, 22), Text = T("대기 중...", "Ready.") };
            Button bStartQ = new Button { Location = new Point(15, 282), Size = new Size(515, 38), Text = T("일괄 대기열 작업 시작", "Start Batch Queue"), BackColor = Color.Orange };

            bStartQ.Click += (s2, e2) => {
                if (lbFiles.Items.Count == 0) { MessageBox.Show(T("처리할 파일을 먼저 추가하세요.", "Please add files first."), T("안내", "Info"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                List<string> queue = new List<string>();
                foreach (object item in lbFiles.Items) queue.Add(item.ToString());
                int qMode = cMode.SelectedIndex;

                bStartQ.Enabled = false;
                bAdd.Enabled = false;
                bRem.Enabled = false;
                SetTaskRunningState(true, null);

                if (preventSleep) {
                    try { SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED); } catch { }
                }

                ThreadPool.QueueUserWorkItem(st => {
                    int okCnt = 0;
                    for (int i = 0; i < queue.Count; i++) {
                        string src = queue[i];
                        string dir = Path.GetDirectoryName(src);
                        string name = Path.GetFileNameWithoutExtension(src);
                        string args;
                        string outputLabel;
                        if (qMode == 0) {
                            string dst = Path.Combine(dir, name + "_batch.esd");
                            if (File.Exists(dst) || Directory.Exists(dst))
                                dst = CreateNonConflictingBatchOutputPath(dir, name + "_batch", ".esd");
                            outputLabel = dst;
                            args = string.Format("/Export-Image /SourceImageFile:\"{0}\" /SourceIndex:all /DestinationImageFile:\"{1}\" /Compress:recovery", src, dst);
                        } else if (qMode == 1) {
                            string dst = Path.Combine(dir, name + "_batch.wim");
                            if (File.Exists(dst) || Directory.Exists(dst))
                                dst = CreateNonConflictingBatchOutputPath(dir, name + "_batch", ".wim");
                            outputLabel = dst;
                            args = string.Format("/Export-Image /SourceImageFile:\"{0}\" /SourceIndex:all /DestinationImageFile:\"{1}\" /Compress:max", src, dst);
                        } else {
                            string outputBaseName = name + "_batch";
                            if (GetSplitOutputFiles(dir, outputBaseName).Count > 0)
                                outputBaseName = CreateNonConflictingSplitBaseName(dir, outputBaseName);
                            string dst = Path.Combine(dir, outputBaseName + ".swm");
                            outputLabel = dst;
                            args = string.Format("/Split-Image /ImageFile:\"{0}\" /SWMFile:\"{1}\" /FileSize:4000", src, dst);
                        }

                        if (qMode != 2 && !string.IsNullOrEmpty(scratchDir) && Directory.Exists(scratchDir)) {
                            args += string.Format(" /ScratchDir:\"{0}\"", scratchDir);
                        }

                        int idx = i + 1;
                        int total = queue.Count;
                        SafeUiInvoke(() => {
                            if (!qForm.IsDisposed) lStatus.Text = string.Format("({0}/{1}) 처리 중: {2}", idx, total, Path.GetFileName(src));
                            txtConvLog.AppendText(string.Format("[일괄 대기열 {0}/{1}] {2} -> {3}\r\n", idx, total, src, outputLabel));
                        });
                        LogToFile(string.Format("일괄 대기열 {0}/{1} 시작: {2}", idx, total, src));

                        try {
                            ProcessStartInfo psi = new ProcessStartInfo {
                                FileName = "dism.exe",
                                Arguments = args,
                                UseShellExecute = false,
                                RedirectStandardOutput = true,
                                RedirectStandardError = true,
                                StandardOutputEncoding = Encoding.Default,
                                StandardErrorEncoding = Encoding.Default,
                                CreateNoWindow = true
                            };
                            using (Process p = Process.Start(psi)) {
                                string outLog = p.StandardOutput.ReadToEnd();
                                string errLog = p.StandardError.ReadToEnd();
                                p.WaitForExit();
                                if (p.ExitCode == 0) {
                                    okCnt++;
                                    LogToFile("일괄 대기열 항목 성공: " + src);
                                } else {
                                    string failMsg = string.Format("[실패 ExitCode:{0}] {1} {2}", p.ExitCode, outLog.Trim(), errLog.Trim());
                                    LogToFile("일괄 대기열 항목 실패: " + src + " -> " + failMsg);
                                    SafeUiInvoke(() => txtConvLog.AppendText(failMsg + "\r\n"));
                                }
                            }
                        } catch (Exception ex) {
                            LogToFile("일괄 대기열 예외: " + ex.Message);
                        }
                    }

                    SafeUiInvoke(() => {
                        if (preventSleep) {
                            try { SetThreadExecutionState(ES_CONTINUOUS); } catch { }
                        }
                        SetTaskRunningState(false, null);
                        if (!qForm.IsDisposed) {
                            bStartQ.Enabled = true;
                            bAdd.Enabled = true;
                            bRem.Enabled = true;
                        }
                        string msg = string.Format("일괄 처리 완료: 총 {0}개 중 {1}개 성공", queue.Count, okCnt);
                        if (!qForm.IsDisposed) lStatus.Text = msg;
                        txtConvLog.AppendText(msg + "\r\n");
                        MessageBox.Show(msg, "일괄 대기열 완료", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        HandleCompletionActions();
                    });
                });
            };

            qForm.Controls.Add(lbFiles); qForm.Controls.Add(bAdd); qForm.Controls.Add(bRem);
            qForm.Controls.Add(cMode); qForm.Controls.Add(lStatus); qForm.Controls.Add(bStartQ);
            ApplyThemeToForm(qForm);
            qForm.ShowDialog(this);
        }

        private void SetTaskRunningState(bool running, Button activeStopBtn)
        {
            isTaskRunning = running;
            btnStart.Enabled = !running;
            btnMergeStart.Enabled = !running;
            string convIndex;
            btnConvStart.Enabled = !running && TryGetConvertIndex(out convIndex);
            if (btnCapStart != null) btnCapStart.Enabled = !running;
            if (btnApplyImg != null) btnApplyImg.Enabled = !running;
            if (btnVerifyHash != null) btnVerifyHash.Enabled = !running;
            if (btnWimOptimize != null) btnWimOptimize.Enabled = !running;
            if (btnDismCleanup != null) btnDismCleanup.Enabled = !running;
            if (btnBatchQueue != null) btnBatchQueue.Enabled = !running;
            int mountIndex;
            if (btnMountImg != null) btnMountImg.Enabled = !running && TryGetMountIndex(out mountIndex);
            if (btnMntStatus != null) btnMntStatus.Enabled = !running;
            if (btnAddDriver != null) btnAddDriver.Enabled = !running;
            if (btnAddPkg != null) btnAddPkg.Enabled = !running;
            if (btnUnmountCommit != null) btnUnmountCommit.Enabled = !running;
            if (btnUnmountDiscard != null) btnUnmountDiscard.Enabled = !running;
            if (btnVhdxTest != null) btnVhdxTest.Enabled = !running;

            btnStopSplit.Enabled = false;
            btnStopMerge.Enabled = false;
            btnStopConv.Enabled = false;
            if (btnStopCap != null) btnStopCap.Enabled = false;
            if (btnStopMnt != null) btnStopMnt.Enabled = false;
            if (running && activeStopBtn != null) {
                activeStopBtn.Enabled = true;
            }
        }

        private bool IsRemovableDrive(string path)
        {
            try {
                string root = Path.GetPathRoot(path);
                if (string.IsNullOrEmpty(root)) return false;
                DriveInfo di = new DriveInfo(root);
                return di.DriveType == DriveType.Removable;
            } catch {
                return false;
            }
        }

        private string FormatElapsed(TimeSpan ts)
        {
            if (ts.TotalHours >= 1) {
                return string.Format("{0}시간 {1}분 {2}초", (int)ts.TotalHours, ts.Minutes, ts.Seconds);
            }
            if (ts.TotalMinutes >= 1) {
                return string.Format("{0}분 {1}초", (int)ts.TotalMinutes, ts.Seconds);
            }
            return string.Format("{0:0.0}초", ts.TotalSeconds);
        }

        private void RunDismAsync(string arguments, TextBox logBox, ProgressBar prg, Label lblPrg, Button activeStopBtn, string taskTitle, Action<TimeSpan> onSuccess, Action onFailure = null, Func<int, string, string, string> onFailureDetails = null, Action onProcessSuccess = null)
        {
            if (!string.IsNullOrEmpty(scratchDir) && Directory.Exists(scratchDir) &&
                !arguments.StartsWith("/Split-Image", StringComparison.OrdinalIgnoreCase) &&
                arguments.IndexOf("/ScratchDir", StringComparison.OrdinalIgnoreCase) < 0) {
                arguments += string.Format(" /ScratchDir:\"{0}\"", scratchDir);
            }
            string executable = isWinPe ? Path.Combine(Environment.SystemDirectory, "dism.exe") : "dism.exe";
            RunProcessSequenceAsync(executable, new List<string> { arguments }, "DISM", logBox, prg, lblPrg, activeStopBtn, taskTitle, onSuccess, onFailure, onFailureDetails, onProcessSuccess);
        }

        private void RunProcessSequenceAsync(string executable, List<string> commandArguments, string engineName, TextBox logBox, ProgressBar prg, Label lblPrg, Button activeStopBtn, string taskTitle, Action<TimeSpan> onSuccess, Action onFailure = null, Func<int, string, string, string> onFailureDetails = null, Action onProcessSuccess = null)
        {
            DateTime startTime = DateTime.Now;
            bool highPriority = (chkHighPriority != null && chkHighPriority.Checked);
            if (isWinPe) {
                AppendWinPeRecoveryLog("Operation=" + taskTitle + "; Engine=" + engineName);
                foreach (string command in commandArguments) AppendWinPeRecoveryLog("COMMAND: " + executable + " " + command);
            }
            if (debugLog) {
                foreach (string command in commandArguments) {
                    string dbg = "[DEBUG] " + executable + " " + command;
                    logBox.AppendText(dbg + "\r\n");
                    LogToFile(dbg);
                }
            }
            if (preventSleep) {
                try { SetThreadExecutionState(ES_CONTINUOUS | ES_SYSTEM_REQUIRED); } catch { }
            }

            isCancelRequested = false;
            SetTaskRunningState(true, activeStopBtn);
            StartAnimation(prg, lblPrg, taskTitle);

            ThreadPool.QueueUserWorkItem(state => {
                int exitCode = 0;
                string errorMsg = null;
                string failureReport = null;
                StringBuilder processOutputBuilder = new StringBuilder();
                object processOutputLock = new object();

                try {
                    foreach (string command in commandArguments) {
                        if (isCancelRequested) break;
                        ProcessStartInfo psi = new ProcessStartInfo {
                            FileName = executable,
                            Arguments = command,
                            UseShellExecute = false,
                            RedirectStandardOutput = true,
                            RedirectStandardError = true,
                            StandardOutputEncoding = Encoding.Default,
                            StandardErrorEncoding = Encoding.Default,
                            CreateNoWindow = true
                        };
                        using (Process p = new Process { StartInfo = psi }) {
                            DataReceivedEventHandler lineHandler = (s, ev) => {
                                if (string.IsNullOrEmpty(ev.Data)) return;
                                string line = ev.Data.Trim();
                                if (string.IsNullOrEmpty(line)) return;
                                lock (processOutputLock) processOutputBuilder.AppendLine(line);
                                if (isWinPe) AppendWinPeRecoveryLog("PROCESS OUTPUT: " + line);

                                Match m = Regex.Match(line, @"(\d+(?:\.\d+)?)%");
                                this.BeginInvoke((MethodInvoker)delegate {
                                    if (m.Success) {
                                        double pct;
                                        if (double.TryParse(m.Groups[1].Value, out pct)) {
                                            int val = Math.Max(0, Math.Min(100, (int)Math.Round(pct)));
                                            if (prg.Style != ProgressBarStyle.Blocks) prg.Style = ProgressBarStyle.Blocks;
                                            prg.Value = val;
                                            double elSec = (DateTime.Now - startTime).TotalSeconds;
                                            if (pct >= 1.0 && pct < 100.0 && elSec >= 2.0) {
                                                double remSec = elSec * (100.0 - pct) / pct;
                                                lblPrg.Text = string.Format("{0} ({1:0.0}%) | 경과: {2} | 남은 예상: ~{3}",
                                                    taskTitle, pct, FormatElapsed(TimeSpan.FromSeconds(elSec)), FormatElapsed(TimeSpan.FromSeconds(remSec)));
                                            } else {
                                                lblPrg.Text = string.Format("{0} 처리 중... ({1:0.0}%)", taskTitle, pct);
                                            }
                                        }
                                    } else {
                                        logBox.AppendText(line + "\r\n");
                                    }
                                });
                            };
                            p.OutputDataReceived += lineHandler;
                            p.ErrorDataReceived += lineHandler;

                            lock (processLock) {
                                currentProcess = p;
                            }
                            p.Start();
                            if (highPriority) {
                                try { p.PriorityClass = ProcessPriorityClass.AboveNormal; } catch { }
                            }
                            p.BeginOutputReadLine();
                            p.BeginErrorReadLine();
                            p.WaitForExit();
                            p.WaitForExit();
                            lock (processLock) {
                                exitCode = p.ExitCode;
                                currentProcess = null;
                            }
                        }
                        if (exitCode != 0) break;
                    }
                } catch (Exception ex) {
                    errorMsg = ex.Message;
                    lock (processLock) {
                        currentProcess = null;
                    }
                }

                if (!isCancelRequested && errorMsg == null && exitCode == 0 && onProcessSuccess != null) {
                    try {
                        onProcessSuccess();
                    } catch (Exception ex) {
                        errorMsg = ex.Message;
                    }
                }

                TimeSpan elapsed = DateTime.Now - startTime;
                string cleanupError = null;
                if (onFailure != null && (isCancelRequested || errorMsg != null || exitCode != 0)) {
                    try {
                        onFailure();
                    } catch (Exception ex) {
                        cleanupError = ex.Message;
                    }
                }
                if (onFailureDetails != null && !isCancelRequested && (errorMsg != null || exitCode != 0)) {
                    try {
                        string processOutput;
                        lock (processOutputLock) processOutput = processOutputBuilder.ToString();
                        failureReport = onFailureDetails(exitCode, errorMsg, processOutput);
                    } catch (Exception ex) {
                        failureReport = T("실패 진단 정보를 수집하지 못했습니다: ", "Could not collect failure diagnostics: ") + ex.Message;
                    }
                }
                if (isWinPe) {
                    AppendWinPeRecoveryLog(string.Format(CultureInfo.InvariantCulture,
                        "RESULT: {0}; ExitCode={1}; Elapsed={2}; Cancelled={3}; Error={4}; FailureDetails={5}",
                        errorMsg == null && exitCode == 0 && !isCancelRequested ? "succeeded" : "failed",
                        exitCode, FormatElapsed(elapsed), isCancelRequested, errorMsg ?? "", failureReport ?? cleanupError ?? ""));
                }
                this.BeginInvoke((MethodInvoker)delegate {
                    if (preventSleep) {
                        try { SetThreadExecutionState(ES_CONTINUOUS); } catch { }
                    }
                    StopAnimation(prg, lblPrg);
                    SetTaskRunningState(false, null);
                    if (!string.IsNullOrEmpty(activeOperationRecordId)) {
                        string trackedState = isCancelRequested ? "cancelled" :
                            (errorMsg != null || exitCode != 0 ? "failed" : "succeeded");
                        string trackedResult = trackedState == "failed"
                            ? taskTitle + " failed (ExitCode " + exitCode.ToString(CultureInfo.InvariantCulture) + ")"
                            : taskTitle + " " + trackedState;
                        CompleteTrackedOperation(activeOperationRecordId, trackedState, elapsed, trackedResult, null);
                    }

                    if (isCancelRequested) {
                        logBox.AppendText("안내: 사용자에 의해 작업을 강제 중지하였습니다.\r\n");
                    } else if (errorMsg != null) {
                        logBox.AppendText("오류: " + errorMsg + "\r\n");
                        LogToFile(taskTitle + " 예외: " + errorMsg);
                        string failureMessage = taskTitle + " 중 오류가 발생했습니다: " + errorMsg;
                        if (!string.IsNullOrWhiteSpace(failureReport)) {
                            logBox.AppendText(failureReport + "\r\n");
                            LogToFile(taskTitle + " 진단 정보:\r\n" + failureReport);
                            failureMessage += T("\n\n상세한 마운트 상태와 복구 주의사항을 작업 로그에서 확인하세요. 실패한 언마운트 명령을 반복하거나 /Cleanup-Wim으로 강제 정리하지 마세요.",
                                "\n\nReview the mount status and recovery guidance in the task log. Do not repeat the failed unmount or force cleanup with /Cleanup-Wim.");
                        }
                        MessageBox.Show(failureMessage, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    } else if (exitCode == 0) {
                        onSuccess(elapsed);
                    } else {
                        logBox.AppendText("오류 발생: " + engineName + " 실행 실패 (ExitCode: " + exitCode + ")\r\n");
                        LogToFile(taskTitle + " " + engineName + " 실패 (ExitCode: " + exitCode + ")");
                        string failureMessage = taskTitle + " 중 " + engineName + " 오류가 발생했습니다. (ExitCode: " + exitCode + ")";
                        if (!string.IsNullOrWhiteSpace(failureReport)) {
                            logBox.AppendText(failureReport + "\r\n");
                            LogToFile(taskTitle + " 진단 정보:\r\n" + failureReport);
                            failureMessage += T("\n\n상세한 마운트 상태와 복구 주의사항을 작업 로그에서 확인하세요. 실패한 언마운트 명령을 반복하거나 /Cleanup-Wim으로 강제 정리하지 마세요.",
                                "\n\nReview the mount status and recovery guidance in the task log. Do not repeat the failed unmount or force cleanup with /Cleanup-Wim.");
                        }
                        MessageBox.Show(failureMessage, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    if (!string.IsNullOrEmpty(cleanupError)) {
                        string cleanupMessage = T("임시 출력 파일을 정리하지 못했습니다: ", "Could not remove the temporary output file: ") + cleanupError;
                        logBox.AppendText("오류: " + cleanupMessage + "\r\n");
                        LogToFile(taskTitle + " 임시 파일 정리 실패: " + cleanupError);
                        MessageBox.Show(cleanupMessage, T("임시 파일 정리 실패", "Temporary file cleanup failed"),
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                });
            });
        }

        private void StartSplit(object sender, EventArgs e)
        {
            if (isTaskRunning) {
                MessageBox.Show("이미 다른 작업이 진행 중입니다. 완료 또는 중지 후 다시 시도하세요.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string wimPath = txtFile.Text;
            string outDir = txtOut.Text;
            int sizeMB = GetSelectedSizeMB();

            if (!File.Exists(wimPath)) {
                MessageBox.Show("지정한 WIM/ESD 파일을 찾을 수 없습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (Path.GetExtension(wimPath).Equals(".esd", StringComparison.OrdinalIgnoreCase)) {
                MessageBox.Show("Windows DISM(/Split-Image)은 .esd 파일의 직접 분할을 지원하지 않습니다.\n먼저 [포맷 변환 & 에디션 추출] 탭에서 'ESD ➔ WIM' 변환을 진행한 뒤 분할하세요.", "ESD 분할 안내", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!Directory.Exists(outDir)) {
                MessageBox.Show("지정한 출력 폴더가 존재하지 않습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            long sourceBytes = new FileInfo(wimPath).Length;
            if (!ConfirmDestinationPreflight(T("WIM 분할", "Split WIM"), wimPath, outDir,
                false, sourceBytes, T("전체 이미지", "all image indexes"),
                T("펌웨어/파티션 변경 없음", "No firmware/partition changes"), false)) return;

            string wimFileName = Path.GetFileNameWithoutExtension(wimPath);
            List<string> existingSwm = GetSplitOutputFiles(outDir, wimFileName);
            string existingChecksumPath = Path.Combine(outDir, wimFileName + ".checksum.sha256");
            if (existingSwm.Count > 0 || File.Exists(existingChecksumPath) || Directory.Exists(existingChecksumPath)) {
                DialogResult ow = MessageBox.Show(
                    string.Format("출력 폴더에 같은 분할 이름의 기존 파일 또는 체크섬이 있습니다.\n기존 파일은 보존하고 새 분할 세트({0}.swm 계열)를 고유한 이름으로 생성하시겠습니까?",
                        wimFileName),
                    "기존 파일 보존", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (ow != DialogResult.Yes) return;
                wimFileName = CreateNonConflictingSplitBaseName(outDir, wimFileName);
                txtLog.AppendText("기존 분할 파일은 보존합니다. 새 출력 이름: " + wimFileName + ".swm\r\n");
            }

            bool useStaging = chkStageLocalSsd.Checked && IsRemovableDrive(outDir);
            string workDir = useStaging
                ? Path.Combine(Path.GetTempPath(), "WimSplitter_Stage_" + Guid.NewGuid().ToString("N").Substring(0, 8))
                : outDir;
            if (useStaging && !Directory.Exists(workDir)) {
                Directory.CreateDirectory(workDir);
            }
            string swmPath = Path.Combine(workDir, wimFileName + ".swm");

            txtLog.AppendText("===========================================\r\n");
            txtLog.AppendText("작업 시작: DISM으로 파일 분할 진행 중...\r\n");
            txtLog.AppendText("원본 파일: " + wimPath + "\r\n");
            txtLog.AppendText("저장 위치: " + Path.Combine(outDir, wimFileName + ".swm") + (useStaging ? " (로컬 임시 스테이징 사용)" : "") + "\r\n");
            txtLog.AppendText("분할 크기: " + sizeMB + " MB\r\n");
            LogToFile("분할 작업 시작: " + wimPath + " -> " + outDir);

            string args = string.Format("/Split-Image /ImageFile:\"{0}\" /SWMFile:\"{1}\" /FileSize:{2}", wimPath, swmPath, sizeMB);
            OperationRecord trackedSplitOperation = BeginTrackedOperation("split", wimPath, outDir, "", "DISM");
            if (trackedSplitOperation == null) return;
            string trackedSplitOperationId = trackedSplitOperation.Id;
            RunDismAsync(args, txtLog, prgSplit, lblSplitProgress, btnStopSplit, "WIM 분할", elapsed => {
                txtLog.AppendText(string.Format("성공: .swm 파일 분할 완료! (DISM 소요: {0})\r\n", FormatElapsed(elapsed)));
                LogToFile("분할 성공: " + outDir + " (" + FormatElapsed(elapsed) + ")");

                Action finalizeSplit = () => {
                    if (chkGenChecksum.Checked) {
                        GenerateSha256ChecksumsAsync(outDir, wimFileName, elapsed);
                    } else {
                        MessageBox.Show(string.Format("분할 작업이 성공적으로 완료되었습니다!\n소요 시간: {0}\n저장 폴더: {1}", FormatElapsed(elapsed), outDir), "성공", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        if (chkOpenFolder.Checked && Directory.Exists(outDir)) {
                            Process.Start("explorer.exe", outDir);
                        }
                        HandleCompletionActions();
                    }
                };

                if (useStaging) {
                    txtLog.AppendText("로컬 스테이징 파일들을 USB 대상 폴더로 복사 중...\r\n");
                    SetTaskRunningState(true, null);
                    StartAnimation(prgSplit, lblSplitProgress, "USB 복사");
                    ThreadPool.QueueUserWorkItem(st => {
                        string copyErr = null;
                        try {
                            string[] stagedFiles = Directory.GetFiles(workDir, wimFileName + "*.swm");
                            for (int i = 0; i < stagedFiles.Length; i++) {
                                string src = stagedFiles[i];
                                string dst = Path.Combine(outDir, Path.GetFileName(src));
                                File.Copy(src, dst, false);
                                int idx = i + 1;
                                int total = stagedFiles.Length;
                                this.BeginInvoke((MethodInvoker)delegate {
                                    txtLog.AppendText(string.Format("복사 완료 ({0}/{1}): {2}\r\n", idx, total, Path.GetFileName(src)));
                                });
                            }
                            Directory.Delete(workDir, true);
                        } catch (Exception ex) {
                            copyErr = ex.Message;
                        }
                        this.BeginInvoke((MethodInvoker)delegate {
                            StopAnimation(prgSplit, lblSplitProgress);
                            SetTaskRunningState(false, null);
                            if (copyErr != null) {
                                CompleteTrackedOperation(trackedSplitOperationId, "failed", elapsed,
                                    "DISM split succeeded but staged copy failed: " + copyErr, null);
                                txtLog.AppendText("USB 복사 오류: " + copyErr + "\r\n");
                                MessageBox.Show("USB 복사 중 오류가 발생했습니다: " + copyErr, "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            } else {
                                finalizeSplit();
                            }
                        });
                    });
                } else {
                    finalizeSplit();
                }
            });
        }

        private void GenerateSha256ChecksumsAsync(string outDir, string baseName, TimeSpan dismElapsed)
        {
            txtLog.AppendText("SHA-256 해시 검증 파일 비동기 생성 중...\r\n");
            SetTaskRunningState(true, null);
            StartAnimation(prgSplit, lblSplitProgress, "SHA-256 해시 계산");

            ThreadPool.QueueUserWorkItem(state => {
                string hashErr = null;
                string checksumPath = Path.Combine(outDir, baseName + ".checksum.sha256");
                try {
                    List<string> files = GetSplitOutputFiles(outDir, baseName);
                    files.Sort(StringComparer.OrdinalIgnoreCase);
                    StringBuilder sb = new StringBuilder();
                    using (SHA256 sha = SHA256.Create()) {
                        foreach (string file in files) {
                            using (FileStream fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1048576)) {
                                byte[] hash = sha.ComputeHash(fs);
                                string hashStr = BitConverter.ToString(hash).Replace("-", "").ToLower();
                                sb.AppendLine(string.Format("{0} *{1}", hashStr, Path.GetFileName(file)));
                            }
                        }
                    }
                    string checksumTemp = checksumPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try {
                        File.WriteAllText(checksumTemp, sb.ToString(), Encoding.UTF8);
                        File.Move(checksumTemp, checksumPath);
                    } finally {
                        if (File.Exists(checksumTemp)) File.Delete(checksumTemp);
                    }
                } catch (Exception ex) {
                    hashErr = ex.Message;
                }

                this.BeginInvoke((MethodInvoker)delegate {
                    StopAnimation(prgSplit, lblSplitProgress);
                    SetTaskRunningState(false, null);
                    if (hashErr != null) {
                        txtLog.AppendText("해시 생성 중 예외: " + hashErr + "\r\n");
                    } else {
                        txtLog.AppendText("해시 검증 파일 (.checksum.sha256) 생성 완료!\r\n");
                    }
                    if (hashErr == null && chkAutoVerify != null && chkAutoVerify.Checked && File.Exists(checksumPath)) {
                        VerifyChecksumFileAsync(checksumPath, (allOk, verifySummary) => {
                            MessageBox.Show(string.Format("분할 및 자동 검증이 완료되었습니다!\n소요 시간: {0}\n검증 결과: {1}\n저장 폴더: {2}", FormatElapsed(dismElapsed), verifySummary, outDir),
                                "완료", MessageBoxButtons.OK, allOk ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                            if (chkOpenFolder.Checked && Directory.Exists(outDir)) {
                                Process.Start("explorer.exe", outDir);
                            }
                            HandleCompletionActions();
                        });
                        return;
                    }
                    MessageBox.Show(string.Format("분할 작업이 성공적으로 완료되었습니다!\n소요 시간: {0}\n저장 폴더: {1}", FormatElapsed(dismElapsed), outDir), "성공", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    if (chkOpenFolder.Checked && Directory.Exists(outDir)) {
                        Process.Start("explorer.exe", outDir);
                    }
                    HandleCompletionActions();
                });
            });
        }

        private void StartMerge(object sender, EventArgs e)
        {
            if (isTaskRunning) {
                MessageBox.Show("이미 다른 작업이 진행 중입니다. 완료 또는 중지 후 다시 시도하세요.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string swmPath = txtMergeSwm.Text;
            string outWimPath = txtMergeOutWim.Text;

            if (!File.Exists(swmPath)) {
                MessageBox.Show("첫번째 SWM 파일을 찾을 수 없습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (string.IsNullOrEmpty(outWimPath)) {
                MessageBox.Show("생성될 WIM 파일 경로를 지정해 주세요.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            bool outputExists = File.Exists(outWimPath);
            if (outputExists) {
                DialogResult ow = MessageBox.Show("대상 WIM 파일이 이미 존재합니다.\n기존 파일을 삭제하고 새로 생성하시겠습니까?", "덮어쓰기 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (ow != DialogResult.Yes) return;
            }

            string dir = Path.GetDirectoryName(swmPath);
            string baseName = Path.GetFileNameWithoutExtension(swmPath);
            if (baseName.EndsWith("1", StringComparison.OrdinalIgnoreCase)) {
                baseName = baseName.Substring(0, baseName.Length - 1);
            }
            string swmPattern = Path.Combine(dir, baseName + "*.swm");
            long totalSwmBytes = 0;
            string[] inputSwmFiles;
            try {
                inputSwmFiles = Directory.GetFiles(dir, baseName + "*.swm");
                foreach (string f in inputSwmFiles) totalSwmBytes += new FileInfo(f).Length;
            } catch (Exception ex) {
                MessageBox.Show(T("분할 원본 파일 목록/크기를 확인할 수 없습니다: ", "Could not enumerate or size the source SWM files: ") + ex.Message,
                    T("사전 점검 실패", "Preflight failed"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            string normalizedOutputPath;
            try { normalizedOutputPath = Path.GetFullPath(outWimPath); }
            catch (Exception ex) {
                MessageBox.Show(T("출력 경로가 올바르지 않습니다: ", "The output path is invalid: ") + ex.Message,
                    T("경로 오류", "Path error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            foreach (string input in inputSwmFiles) {
                if (string.Equals(normalizedOutputPath, Path.GetFullPath(input), StringComparison.OrdinalIgnoreCase)) {
                    MessageBox.Show(T("출력 WIM 경로가 입력 SWM 파일과 충돌합니다. 다른 출력 경로를 선택하세요.",
                        "The output WIM path conflicts with an input SWM file. Choose a different output path."),
                        T("원본/대상 충돌", "Source/target conflict"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }
            if (!ConfirmDestinationPreflight(T("SWM 이미지 병합", "Merge SWM images"),
                swmPath, outWimPath, false, totalSwmBytes, "all",
                T("펌웨어/파티션 변경 없음", "No firmware/partition changes"))) return;
            FileInfo originalOutput = outputExists ? new FileInfo(outWimPath) : null;
            long originalOutputLength = originalOutput == null ? 0 : originalOutput.Length;
            DateTime originalOutputLastWriteUtc = originalOutput == null ? DateTime.MinValue : originalOutput.LastWriteTimeUtc;
            string tempOutputPath = CreateTemporaryImageOutputPath(outWimPath);

            txtMergeLog.AppendText("===========================================\r\n");
            txtMergeLog.AppendText("작업 시작: SWM 파일들을 하나의 WIM으로 병합 중...\r\n");
            txtMergeLog.AppendText("기준 SWM: " + swmPath + "\r\n");
            txtMergeLog.AppendText("생성 WIM: " + outWimPath + "\r\n");
            LogToFile("병합 작업 시작: " + swmPath + " -> " + outWimPath);

            if (BeginTrackedOperation("merge", swmPath, outWimPath, "all", "DISM") == null) return;
            string args = string.Format("/Export-Image /SourceImageFile:\"{0}\" /SWMFile:\"{1}\" /SourceIndex:all /DestinationImageFile:\"{2}\"", swmPath, swmPattern, tempOutputPath);
            RunDismAsync(args, txtMergeLog, prgMerge, lblMergeProgress, btnStopMerge, "SWM 병합", elapsed => {
                double outMB = File.Exists(outWimPath) ? (double)new FileInfo(outWimPath).Length / (1024 * 1024) : 0;
                txtMergeLog.AppendText(string.Format("성공: WIM 파일 병합 완료! (소요: {0}, 크기: {1:N1} MB)\r\n", FormatElapsed(elapsed), outMB));
                LogToFile("병합 성공: " + outWimPath + " (" + FormatElapsed(elapsed) + ")");
                MessageBox.Show(string.Format("병합 작업이 성공적으로 완료되었습니다!\n소요 시간: {0}\n생성 파일: {1} ({2:N1} MB)", FormatElapsed(elapsed), outWimPath, outMB), "성공", MessageBoxButtons.OK, MessageBoxIcon.Information);
                string outDir = Path.GetDirectoryName(outWimPath);
                if (chkOpenFolder.Checked && Directory.Exists(outDir)) {
                    Process.Start("explorer.exe", outDir);
                }
                HandleCompletionActions();
            }, () => DeleteTemporaryImageOutput(tempOutputPath), null,
            () => CommitTemporaryImageOutput(tempOutputPath, outWimPath, outputExists, originalOutputLength, originalOutputLastWriteUtc));
        }

        private void StartConvert(object sender, EventArgs e)
        {
            if (isTaskRunning) {
                MessageBox.Show("이미 다른 작업이 진행 중입니다. 완료 또는 중지 후 다시 시도하세요.", "안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string srcPath = txtConvSrc.Text;
            string outPath = txtConvOut.Text;
            string indexStr;
            int mode = cmbConvMode.SelectedIndex;

            if (!File.Exists(srcPath)) {
                MessageBox.Show("원본 이미지 파일을 찾을 수 없습니다.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (!TryGetConvertIndex(out indexStr)) {
                MessageBox.Show(T("원본 이미지의 Index 목록을 조회하고 사용할 항목을 선택하세요. 원본이 바뀌었다면 다시 조회해야 합니다.",
                    "Load the source image indexes and select an entry. Reload the list if the source changed."),
                    T("Index 선택 필요", "Index selection required"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.IsNullOrEmpty(outPath)) {
                MessageBox.Show("출력 파일 경로를 지정해 주세요.", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            bool outputExists = File.Exists(outPath);
            if (outputExists) {
                DialogResult ow = MessageBox.Show("대상 출력 파일이 이미 존재합니다.\n기존 파일을 삭제하고 새로 생성하시겠습니까?", "덮어쓰기 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (ow != DialogResult.Yes) return;
            }

            long srcBytes = new FileInfo(srcPath).Length;
            if (!ConfirmDestinationPreflight(T("이미지 변환/추출", "Convert/extract image"),
                srcPath, outPath, false, srcBytes, indexStr,
                T("펌웨어/파티션 변경 없음", "No firmware/partition changes"))) return;
            FileInfo originalOutput = outputExists ? new FileInfo(outPath) : null;
            long originalOutputLength = originalOutput == null ? 0 : originalOutput.Length;
            DateTime originalOutputLastWriteUtc = originalOutput == null ? DateTime.MinValue : originalOutput.LastWriteTimeUtc;
            string tempOutputPath = CreateTemporaryImageOutputPath(outPath);
            txtConvLog.AppendText("===========================================\r\n");
            txtConvLog.AppendText("작업 시작: DISM 변환/추출 진행 중...\r\n");
            txtConvLog.AppendText("원본: " + srcPath + "\r\n");
            txtConvLog.AppendText("출력: " + outPath + "\r\n");
            LogToFile("변환/추출 시작: " + srcPath + " -> " + outPath);

            string compressOpt = (mode == 0) ? "/Compress:recovery" : "/Compress:max";
            string args = string.Format("/Export-Image /SourceImageFile:\"{0}\" /SourceIndex:{1} /DestinationImageFile:\"{2}\" {3}", srcPath, indexStr, tempOutputPath, compressOpt);

            if (BeginTrackedOperation("convert", srcPath, outPath, indexStr, "DISM") == null) return;
            RunDismAsync(args, txtConvLog, prgConv, lblConvProgress, btnStopConv, "이미지 변환/추출", elapsed => {
                long outBytes = File.Exists(outPath) ? new FileInfo(outPath).Length : 0;
                double srcMB = (double)srcBytes / (1024 * 1024);
                double outMB = (double)outBytes / (1024 * 1024);
                double ratio = (srcBytes > 0) ? (1.0 - (double)outBytes / srcBytes) * 100.0 : 0;
                string summary = string.Format("소요: {0} | {1:N1} MB ➔ {2:N1} MB ({3:+0.0;-0.0;0.0}% 변화)", FormatElapsed(elapsed), srcMB, outMB, -ratio);

                txtConvLog.AppendText("성공: 이미지 변환/추출 완료! (" + summary + ")\r\n");
                LogToFile("변환/추출 성공: " + outPath + " (" + summary + ")");
                MessageBox.Show(string.Format("작업이 성공적으로 완료되었습니다!\n{0}\n생성 파일: {1}", summary, outPath), "성공", MessageBoxButtons.OK, MessageBoxIcon.Information);
                string outDir = Path.GetDirectoryName(outPath);
                if (chkOpenFolder.Checked && Directory.Exists(outDir)) {
                    Process.Start("explorer.exe", outDir);
                }
                HandleCompletionActions();
            }, () => DeleteTemporaryImageOutput(tempOutputPath), null,
            () => CommitTemporaryImageOutput(tempOutputPath, outPath, outputExists, originalOutputLength, originalOutputLastWriteUtc));
        }

        private static string GetAppVersionString()
        {
            return Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
        }

        private ReleaseInfo ParseLatestRelease(string json)
        {
            Match tagMatch = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"(?<tag>[^\"]+)\"", RegexOptions.IgnoreCase);
            Version latestVersion;
            if (!tagMatch.Success ||
                !Version.TryParse(tagMatch.Groups["tag"].Value.Trim().TrimStart('v', 'V'), out latestVersion)) {
                throw new InvalidDataException("The latest GitHub release has no valid semantic version tag.");
            }
            Version currentVersion = Assembly.GetExecutingAssembly().GetName().Version;
            if (latestVersion.CompareTo(currentVersion) <= 0) return null;

            string tag = tagMatch.Groups["tag"].Value.Trim();
            return new ReleaseInfo {
                Version = latestVersion,
                Tag = tag,
                Url = GitHubReleasesUrl + "/tag/" + Uri.EscapeDataString(tag)
            };
        }

        private void CheckForUpdatesAsync()
        {
            ThreadPool.QueueUserWorkItem(state => {
                ReleaseInfo release = null;
                try {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                    HttpWebRequest request = (HttpWebRequest)WebRequest.Create(GitHubReleaseApiUrl);
                    request.Method = "GET";
                    request.Accept = "application/vnd.github+json";
                    request.UserAgent = "AhBi_WimToolkit/" + GetAppVersionString();
                    request.Timeout = 8000;
                    request.ReadWriteTimeout = 8000;
                    string json;
                    using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                    using (StreamReader reader = new StreamReader(response.GetResponseStream())) {
                        json = reader.ReadToEnd();
                    }
                    release = ParseLatestRelease(json);
                } catch (WebException ex) {
                    HttpWebResponse response = ex.Response as HttpWebResponse;
                    string status = response == null ? "network unavailable" : ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture);
                    if (response != null) response.Close();
                    LogToFile("GitHub release check skipped (" + status + "): " + ex.Message);
                } catch (Exception ex) {
                    LogToFile("GitHub release check failed: " + ex.Message);
                }

                if (release == null || this.IsDisposed || !this.IsHandleCreated) return;
                try {
                    this.BeginInvoke((MethodInvoker)delegate {
                        if (!this.IsDisposed) ShowUpdateNotification(release);
                    });
                } catch (InvalidOperationException) {
                    // The main form may close while the background request is finishing.
                }
            });
        }

        private void ShowUpdateNotification(ReleaseInfo release)
        {
            Form updateForm = new Form {
                Text = T("AhBi_WimToolkit 업데이트", "AhBi_WimToolkit Update"),
                Size = new Size(480, 215),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false
            };
            Label message = new Label {
                Location = new Point(18, 18),
                Size = new Size(430, 54),
                Text = string.Format(T("새 버전 v{0}을 사용할 수 있습니다.\n현재 버전: v{1}",
                    "Version v{0} is available.\nCurrent version: v{1}"),
                    release.Version.ToString(3), GetAppVersionString())
            };
            Label repoLabel = new Label {
                Location = new Point(18, 82),
                Size = new Size(430, 22),
                Text = T("저장소: ", "Repository: ") + GitHubRepositoryUrl
            };
            Button updateButton = new Button {
                Location = new Point(185, 132),
                Size = new Size(165, 30),
                Text = T("업데이트 페이지 열기", "Open update page"),
                BackColor = Color.LightSkyBlue
            };
            Button closeButton = new Button {
                Location = new Point(360, 132),
                Size = new Size(88, 30),
                Text = T("닫기", "Close"),
                DialogResult = DialogResult.Cancel
            };
            updateButton.Click += (s, e) => {
                try {
                    Process.Start(new ProcessStartInfo { FileName = release.Url, UseShellExecute = true });
                    updateForm.Close();
                } catch (Exception ex) {
                    MessageBox.Show(T("GitHub 릴리스 페이지를 열 수 없습니다: ", "Could not open the GitHub release page: ") + ex.Message,
                        T("오류", "Error"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            updateForm.Controls.Add(message);
            updateForm.Controls.Add(repoLabel);
            updateForm.Controls.Add(updateButton);
            updateForm.Controls.Add(closeButton);
            updateForm.CancelButton = closeButton;
            ApplyThemeToForm(updateForm);
            updateForm.ShowDialog(this);
        }

        private void ShowDevInfo(object sender, EventArgs e)
        {
            string infoMsg = "=== 제작자 및 공식 채널 안내 ===\n\n" +
                             "• 개발자 / 저작권: AhBiYout\n" +
                             "• 소속 회사: (주)청운정보시스템 / CISNet (https://www.cisnet.co.kr/)\n\n" +
                             "• GitHub 저장소(업데이트 경로): " + GitHubRepositoryUrl + "\n" +
                             "• 업데이트 / 버전 정보: " + GitHubReleasesUrl + "\n" +
                             "• 버그 제보 (Issue Tracker): " + GitHubRepositoryUrl + "/issues\n" +
                             "• 공식 블로그: https://ahbiyoutvibe.blogspot.com/";
            MessageBox.Show(infoMsg, "AhBi_WimToolkit v" + GetAppVersionString() + " - 제작자 및 공식 채널 안내", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
