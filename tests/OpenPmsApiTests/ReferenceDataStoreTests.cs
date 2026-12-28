// RD-1, L3 (docs/specs/api-reads.md, section 3.3): the lists kept on this computer: what a second start takes from them, which files are thrown away, which lists are never in it, how little a normal
// start brings. Without the service and without a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ReferenceDataStoreTests {
		private const string PRACTICE="api.example.com:8443";
		private const string BUILD="build2";
		private const string SERIES="series1";
		private string _folder="";

		[TestInitialize]
		public void Initialize() {
			_folder=Path.Combine(Path.GetTempPath(),"opms-lists-"+Guid.NewGuid().ToString("N"));
		}

		[TestCleanup]
		public void Cleanup() {
			if(Directory.Exists(_folder)) {
				Directory.Delete(_folder,recursive:true);
			}
		}

		///<summary>What the service has: the lists as they are now. It answers as getReferenceData does.</summary>
		private sealed class Service {
			public string Series=SERIES;
			public readonly SortedDictionary<string,string> DictRows=new SortedDictionary<string,string>(StringComparer.Ordinal);
			public int CountBytes;

			public static string GetVersion(string rows) {
				return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rows))).Substring(0,12).ToLowerInvariant();
			}

			public List<ReferenceDataList> Answer(IReadOnlyDictionary<string,string> dictVersions,IEnumerable<string>? names=null) {
				List<string> listNames=(names??DictRows.Keys).ToList();
				string have=string.Join(",",listNames.Where(dictVersions.ContainsKey).Select(x => x+":"+dictVersions[x]));
				List<string> listJson=listNames.Select(x => {
					string version=GetVersion(DictRows[x]);
					return "{\"Name\":\""+x+"\",\"Version\":\""+version+"\""+(dictVersions.TryGetValue(x,out string? versionHeld) && versionHeld==version ? "" : ",\"Rows\":"+DictRows[x])+"}";
				}).ToList();
				string json="["+string.Join(",",listJson)+"]";
				CountBytes=Encoding.UTF8.GetByteCount("/v1/referencedata?Lists="+Uri.EscapeDataString(string.Join(",",listNames))+"&Have="+Uri.EscapeDataString(have))+Zip(Encoding.UTF8.GetBytes(json)).Length;
				return JsonDocument.Parse(json).RootElement.EnumerateArray().Select(x => new ReferenceDataList(x.GetProperty("Name").GetString()!,x.GetProperty("Version").GetString()!,
					x.TryGetProperty("Rows",out JsonElement jsonElement) ? jsonElement : (JsonElement?)null)).ToList();
			}
		}

		private static byte[] Zip(byte[] arrayBytes) {
			using MemoryStream memoryStream=new MemoryStream();
			using(GZipStream gZipStream=new GZipStream(memoryStream,CompressionLevel.Optimal,leaveOpen:true)) {
				gZipStream.Write(arrayBytes,0,arrayBytes.Length);
			}
			return memoryStream.ToArray();
		}

		private static Service MakeService() {
			Service service=new Service();
			service.DictRows["Defs"]="[{\"DefNum\":1,\"ItemName\":\"Broken\"},{\"DefNum\":2,\"ItemName\":\"Confirmed \\u00e9\"}]";
			service.DictRows["Prefs"]="[{\"PrefName\":\"PracticeTitle\",\"ValueString\":\"Example Dental\"}]";
			service.DictRows["ProcedureCodes"]="[]";//a list without rows
			return service;
		}

		private ReferenceDataStore MakeStore(string practice=PRACTICE,string build=BUILD) {
			return new ReferenceDataStore(_folder,practice,build);
		}

		///<summary>A start as the program makes it: once more without versions for what the kept copy could not give.</summary>
		private static ReferenceDataTaken Start(ReferenceDataStore referenceDataStore,Service service) {
			ReferenceDataKept referenceDataKept=referenceDataStore.Read();
			ReferenceDataTaken referenceDataTaken=referenceDataKept.Take(service.Series,service.Answer(referenceDataKept.Versions));
			referenceDataStore.Write(referenceDataTaken);
			if(referenceDataTaken.ListNamesToAskAgain.Count==0) {
				return referenceDataTaken;
			}
			ReferenceDataTaken referenceDataTakenAgain=ReferenceDataKept.Empty.Take(service.Series,service.Answer(ReferenceDataKept.Empty.Versions,referenceDataTaken.ListNamesToAskAgain));
			Assert.AreEqual(0,referenceDataTakenAgain.ListNamesToAskAgain.Count);
			referenceDataStore.Write(referenceDataTakenAgain);
			return referenceDataTakenAgain;
		}

		private static void AssertLists(Service service,ReferenceDataTaken referenceDataTaken) {
			CollectionAssert.AreEqual(service.DictRows.Keys.ToList(),referenceDataTaken.Lists.Keys.OrderBy(x => x,StringComparer.Ordinal).ToList());
			foreach(string name in service.DictRows.Keys) {
				Assert.IsTrue(JsonElement.DeepEquals(JsonDocument.Parse(service.DictRows[name]).RootElement,referenceDataTaken.Lists[name].Rows!.Value),name);
			}
		}

		private string GetPath() {
			return Directory.GetFiles(_folder).Single();
		}

		///<summary>The next start gets nothing from the file and loads all; the one after it is a normal one again.</summary>
		private void AssertThrownAway(ReferenceDataStore referenceDataStore,Service service,string message) {
			string path=GetPath();
			Assert.AreEqual(0,referenceDataStore.Read().Versions.Count,message);
			Assert.IsFalse(File.Exists(path),message+": the file is gone.");
			AssertLists(service,Start(referenceDataStore,service));
			Assert.AreEqual(service.DictRows.Count,referenceDataStore.Read().Versions.Count,message);
		}

		#region Starts
		[TestMethod]
		public void TheFirstStartLoadsAll_TheNextOnlyWhatChanged() {
			Service service=MakeService();
			Assert.AreEqual(0,MakeStore().Read().Versions.Count,"no file, no folder");
			AssertLists(service,Start(MakeStore(),service));
			//Nothing changed: nothing comes, nothing is written.
			DateTime dateTimeWritten=new DateTime(2026,1,2,3,4,5,DateTimeKind.Utc);
			File.SetLastWriteTimeUtc(GetPath(),dateTimeWritten);
			ReferenceDataKept referenceDataKept=MakeStore().Read();
			List<ReferenceDataList> listAnswer=service.Answer(referenceDataKept.Versions);
			Assert.IsTrue(listAnswer.All(x => x.Rows==null));
			AssertLists(service,referenceDataKept.Take(SERIES,listAnswer));
			AssertLists(service,Start(MakeStore(),service));
			Assert.AreEqual(dateTimeWritten,File.GetLastWriteTimeUtc(GetPath()));
			//One list changed.
			service.DictRows["Defs"]="[{\"DefNum\":1,\"ItemName\":\"Broken appointment\"}]";
			referenceDataKept=MakeStore().Read();
			listAnswer=service.Answer(referenceDataKept.Versions);
			Assert.AreEqual("Defs",listAnswer.Single(x => x.Rows!=null).Name);
			AssertLists(service,Start(MakeStore(),service));
			referenceDataKept=MakeStore().Read();
			Assert.IsTrue(service.Answer(referenceDataKept.Versions).All(x => x.Rows==null),"The changed one is kept too, beside the others.");
			Assert.AreEqual(1,Directory.GetFiles(_folder).Length);
		}

		///<summary>The start asks for the lists of the first module and then for the others; an event brings one.</summary>
		[TestMethod]
		public void ListsThatComeInSeveralAnswers_AreKeptTogether() {
			Service service=MakeService();
			ReferenceDataStore referenceDataStore=MakeStore();
			foreach(string name in service.DictRows.Keys) {
				referenceDataStore.Write(ReferenceDataKept.Empty.Take(SERIES,service.Answer(ReferenceDataKept.Empty.Versions,new[] { name })));
			}
			AssertLists(service,MakeStore().Read().Take(SERIES,service.Answer(MakeStore().Read().Versions)));
		}

		///<summary>The rows can't be had without the service's word: the kept copy shows its versions and nothing else.</summary>
		[TestMethod]
		public void TheKeptCopyGivesNothingAway_BeforeTheServiceSaidWhichVersionsHold() {
			CollectionAssert.AreEquivalent(new[] { nameof(ReferenceDataKept.Versions) },typeof(ReferenceDataKept).GetProperties(BindingFlags.Public|BindingFlags.Instance).Select(x => x.Name).ToList());
			CollectionAssert.AreEquivalent(new[] { nameof(ReferenceDataKept.Take) },
				typeof(ReferenceDataKept).GetMethods(BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly).Where(x => !x.IsSpecialName).Select(x => x.Name).ToList());
			Service service=MakeService();
			Start(MakeStore(),service);
			ReferenceDataKept referenceDataKept=MakeStore().Read();
			//A list that the answer does not have is not given out, and one whose version it names otherwise is asked for again.
			ReferenceDataTaken referenceDataTaken=referenceDataKept.Take(SERIES,new[] { new ReferenceDataList("Prefs",referenceDataKept.Versions["Prefs"],null),new ReferenceDataList("Defs","ffffffffffff",null),
				new ReferenceDataList("Sites","ffffffffffff",null) });
			CollectionAssert.AreEqual(new[] { "Prefs" },referenceDataTaken.Lists.Keys.ToList());
			CollectionAssert.AreEqual(new[] { "Defs","Sites" },referenceDataTaken.ListNamesToAskAgain.ToList());
		}

		///<summary>The service's database was restored: its numbers begin again, so nothing of before counts, not even an equal version.</summary>
		[TestMethod]
		public void AnotherSeries_AllIsLoaded_AndNothingOfTheOldSeriesStays() {
			Service service=MakeService();
			Start(MakeStore(),service);
			service.Series="series2";
			ReferenceDataKept referenceDataKept=MakeStore().Read();
			ReferenceDataTaken referenceDataTaken=referenceDataKept.Take(service.Series,service.Answer(referenceDataKept.Versions));
			Assert.AreEqual(0,referenceDataTaken.Lists.Count);
			CollectionAssert.AreEquivalent(service.DictRows.Keys.ToList(),referenceDataTaken.ListNamesToAskAgain.ToList());
			service.DictRows.Remove("Prefs");
			AssertLists(service,Start(MakeStore(),service));
			CollectionAssert.AreEquivalent(new[] { "Defs","ProcedureCodes" },MakeStore().Read().Versions.Keys.ToList());
			AssertLists(service,MakeStore().Read().Take("series2",service.Answer(MakeStore().Read().Versions)));
		}
		#endregion Starts

		#region Files that are thrown away
		[TestMethod]
		public void ADamagedFile_IsThrownAway() {
			Service service=MakeService();
			Start(MakeStore(),service);
			byte[] arrayGood=File.ReadAllBytes(GetPath());
			byte[] arrayChanged=(byte[])arrayGood.Clone();
			arrayChanged[arrayChanged.Length/2]^=1;
			foreach((string message,byte[] arrayBytes) in new[] { ("one bit",arrayChanged),("cut",arrayGood.Take(arrayGood.Length/2).ToArray()),("nothing in it",new byte[0]),
				("something else",Encoding.ASCII.GetBytes("{\"Format\":1}")),("too large",new byte[16*1024*1024+1]) })
			{
				File.WriteAllBytes(GetPath(),arrayBytes);
				AssertThrownAway(MakeStore(),service,message);
			}
		}

		///<summary>Another computer's Windows has another key: here another entropy, which Windows refuses in the same way.</summary>
		[TestMethod]
		public void AFileOfAnotherComputer_IsThrownAway() {
			Service service=MakeService();
			byte[] arrayOther=Encoding.ASCII.GetBytes("another computer");
			ReferenceDataStore referenceDataStoreOther=new ReferenceDataStore(_folder,PRACTICE,BUILD,x => ProtectedData.Protect(x,arrayOther,DataProtectionScope.LocalMachine),
				x => ProtectedData.Unprotect(x,arrayOther,DataProtectionScope.LocalMachine));
			Start(referenceDataStoreOther,service);
			Assert.AreEqual(3,referenceDataStoreOther.Read().Versions.Count);
			AssertThrownAway(MakeStore(),service,"another computer");
		}

		[TestMethod]
		public void AFileOfAnotherVersionOfTheProgram_OrOfAnotherPractice_IsThrownAway() {
			Service service=MakeService();
			Start(MakeStore(build:"build1"),service);
			AssertThrownAway(MakeStore(),service,"another version");
			//Two practices have two files.
			Service serviceOther=new Service();
			serviceOther.DictRows["Defs"]="[]";
			Start(MakeStore("other.example.com"),serviceOther);
			Assert.AreEqual(2,Directory.GetFiles(_folder).Length);
			AssertLists(service,Start(MakeStore(),service));
			//One given the other's name.
			string path=Directory.GetFiles(_folder).OrderBy(x => new FileInfo(x).Length).Last();
			string pathOther=Directory.GetFiles(_folder).Single(x => x!=path);
			File.Move(path,pathOther,overwrite:true);
			AssertThrownAway(MakeStore("other.example.com"),serviceOther,"another practice");
		}

		///<summary>A file that Windows opens and that is still not one of ours: refused as a whole.</summary>
		[TestMethod]
		public void AFileWithWhatItMayNotHave_IsThrownAway() {
			Service service=MakeService();
			ReferenceDataStore MakeOpen() => new ReferenceDataStore(_folder,PRACTICE,BUILD,x => x,x => x);
			Start(MakeOpen(),service);
			using MemoryStream memoryStream=new MemoryStream();
			using(GZipStream gZipStream=new GZipStream(new MemoryStream(File.ReadAllBytes(GetPath())),CompressionMode.Decompress)) {
				gZipStream.CopyTo(memoryStream);
			}
			string json=Encoding.UTF8.GetString(memoryStream.ToArray());
			File.WriteAllBytes(GetPath(),Zip(Encoding.UTF8.GetBytes(json)));
			Assert.AreEqual(3,MakeOpen().Read().Versions.Count,"the file as it is");
			foreach((string message,string jsonBad) in new[] {
				("another form",json.Replace("\"Format\":1","\"Format\":2")),
				("a list that is never kept",json.Replace("\"Name\":\"Defs\"","\"Name\":\"Referrals\"")),
				("a list twice",json.Replace("\"Name\":\"Defs\"","\"Name\":\"Prefs\"")),
				("a version that is none",json.Replace(Service.GetVersion(service.DictRows["Defs"]),"a,Prefs:b")),
				("no series",json.Replace("\""+SERIES+"\"","\"\"")),
				("rows that are none",json.Replace(JsonSerializer.Serialize(JsonDocument.Parse(service.DictRows["Prefs"]).RootElement),"5")),
				("no lists","null"),
				("not whole",json.Substring(0,json.Length-3)),
				("too large unpacked",json+new string(' ',64*1024*1024)),
			}) {
				Assert.AreNotEqual(json,jsonBad,message);
				File.WriteAllBytes(GetPath(),Zip(Encoding.UTF8.GetBytes(jsonBad)));
				AssertThrownAway(MakeOpen(),service,message);
			}
		}

		[TestMethod]
		public void ADiskThatRefuses_StopsNoStart() {
			Service service=MakeService();
			Directory.CreateDirectory(_folder);
			string pathInTheWay=Path.Combine(_folder,"file");
			File.WriteAllText(pathInTheWay,"");
			AssertLists(service,Start(new ReferenceDataStore(pathInTheWay,PRACTICE,BUILD),service));//no folder can be made there
			File.Delete(pathInTheWay);
			Start(MakeStore(),service);
			string path=GetPath();
			using(FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) {//a second program is at it
				AssertLists(service,Start(MakeStore(),service));
			}
			Assert.AreEqual(path,GetPath());
			Assert.AreEqual(3,MakeStore().Read().Versions.Count,"A file in use is not a bad one.");
			AssertLists(service,Start(new ReferenceDataStore(Path.Combine(_folder,"sub"),PRACTICE,BUILD,x => throw new CryptographicException(),x => x),service));
			Assert.AreEqual(0,Directory.Exists(Path.Combine(_folder,"sub")) ? Directory.GetFiles(Path.Combine(_folder,"sub")).Length : 0,"Never without Windows' protection.");
		}
		#endregion Files that are thrown away

		#region What may be in it
		[TestMethod]
		public void TheFileIsProtected() {
			Start(MakeStore(),MakeService());
			byte[] arrayBytes=File.ReadAllBytes(GetPath());
			Assert.IsTrue(arrayBytes.AsSpan().IndexOf(new byte[] { 0x1f,0x8b,0x08 })<0,"not merely packed");
			byte[] arrayPlain=ProtectedData.Unprotect(arrayBytes,Encoding.ASCII.GetBytes("Open PMS - Dental lists kept, v1"),DataProtectionScope.LocalMachine);
			CollectionAssert.AreEqual(new byte[] { 0x1f,0x8b },arrayPlain.Take(2).ToArray());
			Assert.IsFalse(Path.GetFileName(GetPath()).Contains("example"));
		}

		///<summary>Every list the program has in memory was looked at: it is kept, or it is not for a reason. A new one fails here until somebody decides.</summary>
		[TestMethod]
		public void EveryListInMemory_IsKeptOrLeftOutForAReason_AndNoKeptOneHasAForbiddenColumn() {
			Dictionary<string,Type> dictTypes=typeof(Cache).Assembly.GetTypes().Where(x => x.IsNested && !x.IsAbstract).Select(x => (Name: x.DeclaringType!.Name,TypeRow: GetTypeRow(x)))
				.Where(x => x.TypeRow!=null).GroupBy(x => x.Name).ToDictionary(x => x.Key,x => x.First().TypeRow!);
			Assert.IsTrue(dictTypes.Count>100,"Found: "+dictTypes.Count);
			dictTypes.Add(nameof(WikiPages),typeof(WikiPage));//its one master page, without a cache of the common kind
			List<string> listDecided=ReferenceDataLists.Kept.Concat(ReferenceDataLists.LeftOut.Keys).ToList();
			CollectionAssert.AreEqual(dictTypes.Keys.OrderBy(x => x,StringComparer.Ordinal).ToList(),listDecided.OrderBy(x => x,StringComparer.Ordinal).ToList());
			Assert.IsTrue(ReferenceDataLists.LeftOut.Values.All(x => x!=""));
			HashSet<string> hashSetForbidden=ReferenceDataLists.GetColumnsForbidden();
			string[] arrayParts={ "Pass","Secret","Token","SSN","Birth","Pin","PatNum" };
			foreach(string name in ReferenceDataLists.Kept) {
				List<string> listColumns=TableColumns.GetFields(dictTypes[name]).Where(x => !x.IsStatic).Select(x => x.Name).ToList();
				//What the API leaves out of its answer (api-rows.md, section 3) may be a column of a list that is kept, as it never comes; if it does, the list is not kept.
				CollectionAssert.AreEqual(new List<string>(),listColumns.Where(x => hashSetForbidden.Contains(x) && !ApiLeftOut.GetColumns(dictTypes[name]).Contains(x)
					&& !_arrayColumnsNotAnswered.Contains(name+"."+x)).ToList(),name);
				CollectionAssert.AreEqual(new List<string>(),listColumns.Where(x => arrayParts.Any(y => x.Contains(y,StringComparison.Ordinal)) && !hashSetForbidden.Contains(x)
					&& !_arrayColumnsLookedAt.Contains(name+"."+x)).ToList(),name+": a column that sounds like a secret or a patient");
			}
		}

		///<summary>No resource of the API has them (x-excluded-fields in the specification).</summary>
		private static readonly string[] _arrayColumnsNotAnswered={ "Clearinghouses.LoginID","Clearinghouses.Password","Ebills.ElectPassword","Ebills.ElectUserName","HL7Defs.SftpPassword",
			"ProviderErxs.PatNum" };

		///<summary>They only sound so.</summary>
		private static readonly string[] _arrayColumnsLookedAt={ "LanguagePats.LanguagePatNum" };

		private static Type? GetTypeRow(Type type) {
			for(Type? typeBase=type.BaseType;typeBase!=null;typeBase=typeBase.BaseType) {
				if(typeBase.IsGenericType && typeBase.GetGenericTypeDefinition().Name.StartsWith("CacheAbs",StringComparison.Ordinal)) {
					return typeBase.GetGenericArguments()[0];
				}
			}
			return null;
		}

		[TestMethod]
		public void AListWithAPatientOrASecret_IsNotInTheFile_AlsoWhenItSlippedIn() {
			Service service=MakeService();
			Start(MakeStore(),service);
			//Never kept, whatever is in it; and unknown ones.
			service.DictRows["Referrals"]="[]";
			service.DictRows["Userods"]="[{\"UserNum\":1}]";
			service.DictRows["SomethingNew"]="[]";
			//Kept as a rule, now with a field that should have been left out.
			service.DictRows["Defs"]="[{\"DefNum\":1,\"PatNum\":7}]";
			service.DictRows["Providers"]="[{\"ProvNum\":1}]";
			service.DictRows["Clearinghouses"]="[{\"ClearinghouseNum\":1,\"SenderTIN\":\"000000000\"}]";//needs a right
			service.DictRows["HL7Defs"]="[{\"HL7DefNum\":1,\"Below\":{\"sftppassword\":\"x\"}}]";
			service.DictRows["ProcedureCodes"]="{\"CodeNum\":5}";//not even a list
			service.DictRows["Prefs"]="[{\"PrefName\":\"ArchivePassHash\",\"ValueString\":\"x\"}]";
			service.DictRows["ClinicPrefs"]="[{\"ValueString\":\"x\",\"PrefName\":"+(int)PrefName.MassEmailSecret+"}]";
			service.DictRows["ForkSettings"]="[{\"SettingKey\":\"SomeApiKey\",\"SettingValue\":\"x\"}]";
			//Good.
			service.DictRows["Accounts"]="[{\"AccountNum\":1,\"BankNumber\":\"\"},{\"AccountNum\":2,\"BankNumber\":null}]";
			service.DictRows["Clinics"]="[{\"ClinicNum\":1}]";
			AssertLists(service,Start(MakeStore(),service));//used all the same
			CollectionAssert.AreEquivalent(new[] { "Accounts","Clinics" },MakeStore().Read().Versions.Keys.ToList());
			AssertLists(service,Start(MakeStore(),service));
		}

		///<summary>api-preferences.md, 4.1.</summary>
		[TestMethod]
		public void PreferencesWithACredential() {
			foreach(string name in new[] { "ReadOnlyServerMySqlPassHash","ReportingServerMySqlPassHash","ArchivePassHash","ArchiveKey","TerminalClosePassword","CentralManagerPassHash","CentralManagerPassSalt",
				"NewCropPassword","CentralManagerSyncCode","RegistrationKey","UpdateStreamLinePassword","VoiceMailSMB2Password","DistributorKey","BillingElectPassword","EmailPassword","EHREmailPassword",
				"TrojanExpressCollectPassword","UpdateWebProxyPassword","CanadaODAMemberPass","MassEmailSecret","HelpKey","CustomersHQMySqlPassHash","ServicesHqMySqpPasswordObf",
				"BroadcasterErrorAlertEmailSecret","HQVideoToken" })
			{
				Assert.IsTrue(ReferenceDataLists.IsSecretSetting(name,"x"),name);
				Assert.IsFalse(ReferenceDataLists.IsSecretSetting(name,""),name);
			}
			foreach(string name in new[] { nameof(PrefName.PracticeTitle),nameof(PrefName.PasswordsMustBeStrong),nameof(PrefName.StoreCCtokens) }) {
				Assert.IsFalse(ReferenceDataLists.IsSecretSetting(name,"x"),name);
			}
			Assert.IsFalse(ReferenceDataLists.IsSecretSetting(nameof(PrefName.CloudPasswordNeedsReset),"1"),"a yes or no");
			//The API sends this one as 1 or 0, never what is stored: an older database may hold an old text there.
			Assert.IsFalse(ReferenceDataLists.IsSecretSetting(nameof(PrefName.DistributorKey),"1"),"a yes or no");
			Assert.IsFalse(ReferenceDataLists.IsSecretSetting(nameof(PrefName.DistributorKey),"0"),"a yes or no");
			Assert.IsTrue(ReferenceDataLists.IsSecretSetting(nameof(PrefName.PracticeBankNumber),"x"),"no credential, but given only with a right");
			Assert.IsFalse(ReferenceDataLists.GetColumnsForbidden().Contains(nameof(Pref.ValueString)),"The other preferences are kept with their values.");
		}
		#endregion What may be in it

		///<summary>The budget of api-reads.md, 15.2: under 20 KB. All lists that are kept, 2 MB of them, of which three changed since the last start; the address and the packed answer are counted. The lists that
		///are not kept come at each start as well, and are not in this count.</summary>
		[TestMethod]
		public void ANormalStart_BringsLessThan20KB() {
			Service service=new Service();
			Random random=new Random(1);
			foreach(string name in ReferenceDataLists.Kept) {
				service.DictRows[name]="["+string.Join(",",Enumerable.Range(1,name=="ProcedureCodes" ? 3000 : 200).Select(x => "{\""+name+"Num\":"+x+",\"Description\":\"Text "+random.Next()+"\",\"ItemOrder\":"+random.Next(1000)
					+",\"IsHidden\":false}"))+"]";
			}
			Assert.IsTrue(service.DictRows.Values.Sum(x => x.Length)>2000000);
			AssertLists(service,Start(MakeStore(),service));
			int countBytesFirst=service.CountBytes;
			foreach(string name in new[] { "Defs","Computers","Operatories" }) {
				service.DictRows[name]=service.DictRows[name].Replace("\"ItemOrder\":1","\"ItemOrder\":2");
			}
			AssertLists(service,Start(MakeStore(),service));
			Console.WriteLine("The first start: "+countBytesFirst+" bytes; a normal one: "+service.CountBytes+"; the file: "+new FileInfo(GetPath()).Length);
			Assert.IsTrue(countBytesFirst>200000,"First: "+countBytesFirst);
			Assert.IsTrue(service.CountBytes<20*1024,"Normal: "+service.CountBytes);
		}
	}
}
