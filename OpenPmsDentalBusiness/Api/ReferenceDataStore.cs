// RD-1, L3 (docs/specs/api-reads.md, section 3.3): the kept copy of the lists in memory on this computer, so that a normal start brings only the lists that changed. One file for each practice in the
// program's data folder of the Windows user, protected by Windows for this computer. It has no patient data, nobody by name and no secret: which lists it may have is said here (ReferenceDataLists), and a list that
// has such a field after all is not written. Its rows are given out only by ReferenceDataKept.Take, that is, after the OpenPMS API has said which versions still hold. A file that is damaged, comes
// from another computer, another practice or another build of the program, or that holds what it may not is thrown away as a whole, and all lists are loaded; so are the lists of another series.
// Losing the file costs one loading, so nothing here throws for the disk.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CodeBase;
using OpenPmsDentalBusiness.Api.PreferencesArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api {
	///<summary>One list as the API's getReferenceData answers it. Immutable.</summary>
	public sealed class ReferenceDataList {
		///<summary>The name of the program's class, for example ProcedureCodes.</summary>
		public string Name { get; }
		public string Version { get; }
		///<summary>As they came, for the reader of the rows. Null: the version this computer named still holds.</summary>
		public JsonElement? Rows { get; }

		public ReferenceDataList(string name,string version,JsonElement? rows) {
			Name=name;
			Version=version;
			Rows=rows;
		}
	}

	///<summary>What a start has after the API answered.</summary>
	public sealed class ReferenceDataTaken {
		public string Series { get; }
		///<summary>By name, each with its rows: those that came, and those kept here whose version the API said still holds.</summary>
		public IReadOnlyDictionary<string,ReferenceDataList> Lists { get; }
		///<summary>To be asked for once more, without a version: the API's data has another series than the kept copy, or it confirmed a version that this computer has not.</summary>
		public IReadOnlyList<string> ListNamesToAskAgain { get; }
		///<summary>Some rows came: there is something to write.</summary>
		internal bool HasNews { get; }

		internal ReferenceDataTaken(string series,IReadOnlyDictionary<string,ReferenceDataList> lists,IReadOnlyList<string> listNamesToAskAgain,bool hasNews) {
			Series=series;
			Lists=lists;
			ListNamesToAskAgain=listNamesToAskAgain;
			HasNews=hasNews;
		}
	}

	///<summary>What this computer kept. It tells only the versions; the rows come out by Take. Immutable.</summary>
	public sealed class ReferenceDataKept {
		///<summary>Nothing kept: all lists are asked for without a version.</summary>
		public static readonly ReferenceDataKept Empty=new ReferenceDataKept("",Array.Empty<ReferenceDataList>());
		private readonly IReadOnlyDictionary<string,ReferenceDataList> _dictLists;

		internal string Series { get; }
		internal IEnumerable<ReferenceDataList> Lists => _dictLists.Values;
		///<summary>To ask the API with, by the name of the list.</summary>
		public IReadOnlyDictionary<string,string> Versions { get; }

		internal ReferenceDataKept(string series,IEnumerable<ReferenceDataList> lists) {
			Series=series;
			_dictLists=lists.ToDictionary(x => x.Name,StringComparer.Ordinal);
			Versions=_dictLists.ToDictionary(x => x.Key,x => x.Value.Version,StringComparer.Ordinal);
		}

		///<summary>Puts the API's answer and the kept lists together. series: of the answer's Openpms-As-Of, "" where the server can't say; two series are never
		///compared, and "" is like none.</summary>
		public ReferenceDataTaken Take(string series,IReadOnlyCollection<ReferenceDataList> listAnswer) {
			Dictionary<string,ReferenceDataList> dictLists=new Dictionary<string,ReferenceDataList>(StringComparer.Ordinal);
			List<string> listNamesToAskAgain=new List<string>();
			foreach(ReferenceDataList referenceDataList in listAnswer) {
				if(referenceDataList.Rows!=null) {
					dictLists[referenceDataList.Name]=referenceDataList;
				}
				else if(series==Series && _dictLists.TryGetValue(referenceDataList.Name,out ReferenceDataList? referenceDataListKept)
					&& referenceDataListKept.Version==referenceDataList.Version)
				{
					dictLists[referenceDataList.Name]=referenceDataListKept;
				}
				else {
					listNamesToAskAgain.Add(referenceDataList.Name);
				}
			}
			return new ReferenceDataTaken(series,dictLists,listNamesToAskAgain,listAnswer.Any(x => x.Rows!=null));
		}
	}

	///<summary>Which lists of getReferenceData this computer may keep in a file, by its table of lists (x-lists in the specification: what each is answered without, and which depend on the user). A list that is
	///named in neither is not kept.</summary>
	public static class ReferenceDataLists {
		///<summary>Definitions, codes, layouts and the practice's settings: no patient, nobody by name, no secret, the same for every user. A test holds this and LeftOut against the lists the program has in memory, and the columns
		///of these against GetColumnsForbidden.</summary>
		public static readonly IReadOnlyCollection<string> Kept=new HashSet<string>(StringComparer.Ordinal) {
			"AccountingAutoPays","Accounts","AlertCategories","AlertCategoryLinks","AppointmentRules","AppointmentTypes","ApptFieldDefs","ApptViewItems","ApptViews","AutoCodeConds","AutoCodeItems",
			"AutoCodes","AutoNoteControls","AutoNotes","AutomationConditions","Automations","CanadianNetworks","Carriers","ChartViews","ClaimFormItems","ClaimForms","Clearinghouses","ClinicPrefs",
			"Clinics","CodeGroups","Computers","Counties","CovCats","CovSpans","Defs","DictCustoms","DiseaseDefs","DisplayFields","DisplayReports","DrugManufacturers","DrugUnits","EFormDefs","EFormFieldDefs",
			"EFormImportRules","Ebills","ElectIDs","EmailTemplates","FeeScheds","FieldDefLinks","ForkSettings","HL7DefFields","HL7DefMessages","HL7DefSegments","HL7Defs","ICD9s","ImagingDevices",
			"InsFilingCodeSubtypes","InsFilingCodes","LanguageForeigns","LanguagePats","Lans","LetterMergeFields","LetterMerges","Letters","Medications","MountDefs","Operatories",
			"OrthoChartTabLinks","OrthoChartTabs","OrthoHardwareSpecs","OrthoRxs","PatFieldDefs","PatFieldPickItems","PayPeriods","Pharmacies","Prefs","Printers","ProcApptColors","ProcButtonItems",
			"ProcButtons","ProcCodeNotes","ProcedureCodes","Programs","ProviderClinicLinks","ProviderErxs","ProviderIdents","QuickPasteCats","QuickPasteNotes","RecallTriggers","RecallTypes",
			"ReplicationServers","RequiredFieldConditions","RequiredFields","SchoolClasses","SchoolCourses","SheetDefs","SheetFieldDefs","SigButDefs","SigElementDefs","Sites","Sops","StateAbbrs",
			"TimeCardRules","ToolButItems","UpdateHistories","UserClinics","UserGroupAttaches","UserGroups","VaccineDefs","ZipCodes",
		};

		///<summary>Never in the file, with the reason; those that getReferenceData has are loaded at each start.</summary>
		public static readonly IReadOnlyDictionary<string,string> LeftOut=new Dictionary<string,string>(StringComparer.Ordinal) {
			//Patients
			["Employers"]="the employers of patients; one who works for themselves is there by name",
			["ProcMultiVisits"]="ProcNum: whose treatment is under way",
			["Referrals"]="patients who refer others are among them: PatNum, name, address and phone number",
			//The staff by name: the specification of getReferenceData wants lists that name people in memory and not in a file.
			["EmailAddresses"]="the mailboxes of users",
			["EmailAutographs"]="names of the staff",
			["Employees"]="names of the staff",
			["Providers"]="names of the staff",
			["Userods"]="the users' names",
			//PerUser in the specification: they depend on who is signed in, and one user's rights and settings have no place in a file that serves the next.
			["GroupPermissions"]="per user: the rights of the user's own groups",
			["ProgramProperties"]="per user, and what staff type for other programs",
			["UserOdPrefs"]="per user: the user's own settings, also for program links",
			//Not in getReferenceData, for the reason that the specification gives, or because nobody needs them.
			["ApiSubscriptions"]="a secret: CustomerKey",
			["ClinicErxs"]="a secret: ClinicKey",
			["EhrSummaryCcds"]="a patient's summary of care",
			["LimitedBetaFeatures"]="nobody asks it anything",
			["UserQueries"]="saved queries end with reading through the API",
		};

		///<summary>Beside those of ApiLeftOut, which need a right.</summary>
		private static readonly HashSet<string> _hashSetColumnsForbidden=new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
			"PatNum","ProcNum",
			"AccessToken","BadgeId","ClinicKey","CustomerKey","EClipboardClinicalPin","ElectPassword","ElectUserName","EmailPassword","LoginID","MobileWebPin","Password","RefreshToken","SftpPassword",
		};

		///<summary>The columns that no list in the file may have a value in.</summary>
		public static HashSet<string> GetColumnsForbidden() {
			HashSet<string> hashSetColumns=new HashSet<string>(_hashSetColumnsForbidden,StringComparer.OrdinalIgnoreCase);
			//A preference's value is left out of single rows, by their name (IsSecretSetting), never of the list. A user's settings, whose value has the same name, are not kept at all (LeftOut).
			hashSetColumns.UnionWith(ApiLeftOut.Types.Where(x => x!=typeof(Pref) && x!=typeof(UserOdPref)).SelectMany(ApiLeftOut.GetColumns));
			return hashSetColumns;
		}

		///<summary>Whether a preference, a clinic's preference or one of the program's own settings holds a credential (docs/specs/api-preferences.md, 4.1). A yes or no is none.</summary>
		public static bool IsSecretSetting(string name,string value) {
			if(value=="" || value=="0" || value=="1") {
				return false;
			}
			if(name==nameof(PrefName.PracticeBankNumber)) {//no credential, but as Clinic.BankNumber: only with a right
				return true;
			}
			PreferenceKey? preferenceKey=PreferenceKeys.Find(name);
			return preferenceKey!=null ? preferenceKey.Type=="secret" : LocalDiagnostics.IsSecretPrefName(name);
		}

		///<summary>The first field of the rows that the file may not have, by its name; null when there is none. The API leaves them out; this is the second lock, for the day it does not. A field without a
		///value is none.</summary>
		public static string? FindForbidden(JsonElement jsonElement) {
			return FindForbidden(jsonElement,GetColumnsForbidden());
		}

		private static string? FindForbidden(JsonElement jsonElement,HashSet<string> hashSetColumns) {
			if(jsonElement.ValueKind==JsonValueKind.Array) {
				return jsonElement.EnumerateArray().Select(x => FindForbidden(x,hashSetColumns)).FirstOrDefault(x => x!=null);
			}
			if(jsonElement.ValueKind!=JsonValueKind.Object) {
				return null;
			}
			string nameSetting="";
			string valueSetting="";
			foreach(JsonProperty jsonProperty in jsonElement.EnumerateObject()) {
				if(hashSetColumns.Contains(jsonProperty.Name) && !IsEmpty(jsonProperty.Value)) {
					return jsonProperty.Name;
				}
				if(jsonProperty.Name==nameof(Pref.PrefName) || jsonProperty.Name==nameof(ForkSetting.SettingKey)) {
					nameSetting=ToSettingName(jsonProperty.Value);
				}
				else if(jsonProperty.Name==nameof(Pref.ValueString) || jsonProperty.Name==nameof(ForkSetting.SettingValue)) {
					valueSetting=jsonProperty.Value.ToString();
				}
				else if(FindForbidden(jsonProperty.Value,hashSetColumns) is string nameBelow) {
					return nameBelow;
				}
			}
			return nameSetting!="" && IsSecretSetting(nameSetting,valueSetting) ? nameSetting : null;
		}

		///<summary>A clinic's preference may come with the number of its name.</summary>
		internal static string ToSettingName(JsonElement jsonElement) {
			return jsonElement.ValueKind==JsonValueKind.Number && jsonElement.TryGetInt32(out int number) ? ((PrefName)number).ToString() : jsonElement.ToString();
		}

		private static bool IsEmpty(JsonElement jsonElement) {
			string text=jsonElement.ValueKind==JsonValueKind.Null ? "" : jsonElement.ToString();
			return text=="" || text=="0" || text.StartsWith("0001-01-01",StringComparison.Ordinal);
		}
	}

	///<summary>The file. Read and Write take some time and belong in the background. Several programs of one Windows user may use it at once: the last one to write wins, and whatever it wrote is
	///checked with the API before it is used.</summary>
	public sealed class ReferenceDataStore {
		///<summary>Of the file's own form.</summary>
		private const int FORMAT=1;
		///<summary>Bounds for a file that is not ours: ten times what a practice needs.</summary>
		private const int COUNT_BYTES_MAX=16*1024*1024;
		private const int COUNT_BYTES_UNPACKED_MAX=64*1024*1024;
		private const int LENGTH_TEXT_MAX=40;
		private static readonly byte[] _arrayEntropy=Encoding.ASCII.GetBytes("Open PMS - Dental lists kept, v1");
		///<summary>One at a time in this program.</summary>
		private static readonly object _lock=new object();
		private readonly string _path;
		private readonly string _practice;
		private readonly string _build;
		private readonly Func<byte[],byte[]> _funcProtect;
		private readonly Func<byte[],byte[]> _funcUnprotect;

		private sealed class KeptFile {
			public int Format { get; set; }
			///<summary>The build of the program: another one can know other columns.</summary>
			public string Build { get; set; }="";
			public string Practice { get; set; }="";
			public string Series { get; set; }="";
			public List<KeptList> Lists { get; set; }=new List<KeptList>();
		}

		private sealed class KeptList {
			public string Name { get; set; }="";
			public string Version { get; set; }="";
			public JsonElement Rows { get; set; }
		}

		///<param name="practice">Whose lists they are: two practices never share a file. It is not written in clear.</param>
		///<param name="build">Of the program.</param>
		///<param name="funcProtect">Tests only: in place of Windows' protection for this computer, with funcUnprotect.</param>
		public ReferenceDataStore(string folder,string practice,string build,Func<byte[],byte[]>? funcProtect=null,Func<byte[],byte[]>? funcUnprotect=null) {
			_practice=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(practice.ToLowerInvariant())));
			_path=Path.Combine(folder,"lists-"+_practice.Substring(0,12)+".dat");
			_build=build;
			//For this computer: a copy of the file is of no use elsewhere. Other users of this computer are kept out by the rights of the folder, which is the Windows user's own.
			_funcProtect=funcProtect??(x => ProtectedData.Protect(x,_arrayEntropy,DataProtectionScope.LocalMachine));
			_funcUnprotect=funcUnprotect??(x => ProtectedData.Unprotect(x,_arrayEntropy,DataProtectionScope.LocalMachine));
		}

		///<summary>practice: the practice's API, or its database.</summary>
		public static ReferenceDataStore ForThisComputer(string practice) {
			string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),ProgramNames.LocalAppDataFolderName,"Lists");
			return new ReferenceDataStore(folder,practice,typeof(ReferenceDataStore).Module.ModuleVersionId.ToString("N"));
		}

		///<summary>What this computer has; Empty when there is no file or it is not to be used. Never throws for the disk or the file.</summary>
		public ReferenceDataKept Read() {
			lock(_lock) {
				return ReadFile();
			}
		}

		///<summary>Keeps the lists that came, beside those the file has already of the same series. Writes nothing when none came. A list that may not be kept, or that has a field it may not have, is not
		///in the file afterwards. Never throws for the disk.</summary>
		public void Write(ReferenceDataTaken referenceDataTaken) {
			if(!referenceDataTaken.HasNews || !IsText(referenceDataTaken.Series)) {
				return;
			}
			lock(_lock) {
				ReferenceDataKept referenceDataKept=ReadFile();
				Dictionary<string,ReferenceDataList> dictLists=(referenceDataKept.Series==referenceDataTaken.Series ? referenceDataKept : ReferenceDataKept.Empty).Lists
					.ToDictionary(x => x.Name,StringComparer.Ordinal);
				foreach(ReferenceDataList referenceDataList in referenceDataTaken.Lists.Values) {
					if(dictLists.TryGetValue(referenceDataList.Name,out ReferenceDataList? referenceDataListKept) && referenceDataListKept.Version==referenceDataList.Version) {
						continue;
					}
					if(IsToKeep(referenceDataList)) {
						dictLists[referenceDataList.Name]=referenceDataList;
					}
					else {
						dictLists.Remove(referenceDataList.Name);
					}
				}
				WriteFile(new KeptFile {
					Format=FORMAT,Build=_build,Practice=_practice,Series=referenceDataTaken.Series,
					Lists=dictLists.Values.OrderBy(x => x.Name,StringComparer.Ordinal).Select(x => new KeptList { Name=x.Name,Version=x.Version,Rows=x.Rows!.Value }).ToList(),
				});
			}
		}

		private static bool IsToKeep(ReferenceDataList referenceDataList) {
			if(!ReferenceDataLists.Kept.Contains(referenceDataList.Name) || !IsText(referenceDataList.Version) || referenceDataList.Rows!.Value.ValueKind!=JsonValueKind.Array) {
				return false;
			}
			string? nameForbidden=ReferenceDataLists.FindForbidden(referenceDataList.Rows!.Value);
			if(nameForbidden==null) {
				return true;
			}
			ApiLog.Write("RD-1: the list "+referenceDataList.Name+" is not kept on this computer: it came with "+nameForbidden+".");
			return false;
		}

		private ReferenceDataKept ReadFile() {
			string reason;
			try {
				if(!File.Exists(_path)) {
					return ReferenceDataKept.Empty;
				}
				if(new FileInfo(_path).Length>COUNT_BYTES_MAX) {
					throw new InvalidDataException("too large");
				}
				KeptFile keptFile=JsonSerializer.Deserialize<KeptFile>(Unpack(_funcUnprotect(File.ReadAllBytes(_path))))??throw new InvalidDataException("empty");
				Check(keptFile);
				return new ReferenceDataKept(keptFile.Series,keptFile.Lists.Select(x => new ReferenceDataList(x.Name,x.Version,x.Rows)));
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {//in use or not allowed: the file itself may be good
				ApiLog.Write("RD-1: the lists kept on this computer could not be read ("+ex.GetType().Name+"); all are loaded.");
				return ReferenceDataKept.Empty;
			}
			catch(InvalidDataException ex) {
				reason=ex.Message;
			}
			catch(Exception ex) when(ex is CryptographicException || ex is JsonException) {//damaged, or protected on another computer
				reason=ex.GetType().Name;
			}
			ApiLog.Write("RD-1: the lists kept on this computer are thrown away ("+reason+"); all are loaded.");
			Delete(_path);
			return ReferenceDataKept.Empty;
		}

		private void Check(KeptFile keptFile) {
			if(keptFile.Format!=FORMAT || keptFile.Build!=_build) {
				throw new InvalidDataException("another version of the program");
			}
			if(keptFile.Practice!=_practice) {
				throw new InvalidDataException("another practice");
			}
			if(!IsText(keptFile.Series) || keptFile.Lists==null
				|| keptFile.Lists.Any(x => x==null || !ReferenceDataLists.Kept.Contains(x.Name) || !IsText(x.Version) || x.Rows.ValueKind!=JsonValueKind.Array)
				|| keptFile.Lists.Select(x => x.Name).Distinct(StringComparer.Ordinal).Count()!=keptFile.Lists.Count)
			{
				throw new InvalidDataException("not a file of lists");
			}
		}

		///<summary>A version or a series, by the pattern of the specification: it goes into an address, with ':' and ',' between.</summary>
		private static bool IsText(string text) {
			return !string.IsNullOrEmpty(text) && text.Length<=LENGTH_TEXT_MAX && text.All(x => char.IsAsciiLetterOrDigit(x) || x=='-' || x=='_');
		}

		private void WriteFile(KeptFile keptFile) {
			string pathNew=_path+".new";
			try {
				byte[] arrayBytes=_funcProtect(Pack(keptFile));
				if(arrayBytes.Length>COUNT_BYTES_MAX) {
					ApiLog.Write("RD-1: the lists are too large to be kept on this computer ("+arrayBytes.Length.ToString(CultureInfo.InvariantCulture)+" bytes).");
					Delete(_path);
					return;
				}
				Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
				File.WriteAllBytes(pathNew,arrayBytes);
				File.Move(pathNew,_path,overwrite:true);//whole or not at all
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is CryptographicException) {
				ApiLog.Write("RD-1: the lists could not be kept on this computer ("+ex.GetType().Name+").");
				Delete(pathNew);
			}
		}

		private static void Delete(string path) {
			try {
				File.Delete(path);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {//read again next time, and thrown away again
				ApiLog.Write("RD-1: a file of lists could not be deleted ("+ex.GetType().Name+").");
			}
		}

		private static byte[] Pack(KeptFile keptFile) {
			using MemoryStream memoryStream=new MemoryStream();
			using(GZipStream gZipStream=new GZipStream(memoryStream,CompressionLevel.Fastest,leaveOpen:true)) {
				JsonSerializer.Serialize(gZipStream,keptFile);
			}
			return memoryStream.ToArray();
		}

		private static byte[] Unpack(byte[] arrayBytes) {
			using MemoryStream memoryStreamPacked=new MemoryStream(arrayBytes);
			using GZipStream gZipStream=new GZipStream(memoryStreamPacked,CompressionMode.Decompress);
			using MemoryStream memoryStream=new MemoryStream();
			byte[] arrayPart=new byte[81920];
			int count;
			while((count=gZipStream.Read(arrayPart,0,arrayPart.Length))>0) {
				if(memoryStream.Length+count>COUNT_BYTES_UNPACKED_MAX) {
					throw new InvalidDataException("too large unpacked");
				}
				memoryStream.Write(arrayPart,0,count);
			}
			return memoryStream.ToArray();
		}
	}
}
