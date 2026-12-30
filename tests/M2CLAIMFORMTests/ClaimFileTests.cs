// The files that the program's own claim connections make, byte for byte, of the made-up practice of ClaimFileData (docs/port-notes/CLAIM-GOLDEN.md): X12 5010 for each receiver that the writer treats differently,
// Renaissance's and the Dutch files, and the words in which a claim that lacks something is refused. Beside each file stands what it was made of: the receiver, the settings and values that differ from Rows.json, and the
// claims. OPMS_CLAIMFILES_RECORD=1 writes them anew, after a deliberate change that the commit names. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using LegacyClaimFile=OpenPmsDentalBusiness.Api.LegacyClaimFile;

namespace M2CLAIMFORMTests {
	///<summary>One file or, for Renaissance and the Dutch claims, the files of one batch.</summary>
	public sealed class ClaimFileCase {
		public readonly string Name;
		public readonly string[] Claims;
		///<summary>For X12: the name of the receiver in ClaimFileTests.DictReceivers.</summary>
		public string Receiver="Standard";
		public EnumClaimMedType MedType=EnumClaimMedType.Dental;
		public Dictionary<PrefName,string> Settings=new Dictionary<PrefName,string>();
		///<summary>Values that differ from Rows.json in this case alone. Get: the key's column is the table's first.</summary>
		public Func<(string Table,long Key,string Column,object Value)[]> FuncChanged=() => Array.Empty<(string,long,string,object)>();

		public ClaimFileCase(string name,params string[] claims) {
			Name=name;
			Claims=claims;
		}

		public override string ToString() => Name;
	}

	[TestClass]
	public partial class ClaimFileTests {
		private const string ENV_RECORD="OPMS_CLAIMFILES_RECORD";
		private const int BATCH_NUM=7;
		private static readonly string[] _arrayTerminators={ "\r\n" };

		#region Receivers
		///<summary>ISA08, and what else the writer looks at. Each but the first has a branch of its own in X837_5010.</summary>
		private static readonly Dictionary<string,Clearinghouse> _dictReceivers=new Dictionary<string,Clearinghouse> {
			{ "Standard",MakeReceiver("RECEIVER1") },{ "Apex",MakeReceiver("99999") },{ "ClaimConnect",MakeReceiver("330989922") },{ "ColoradoMedicaid",MakeReceiver("100000",x => x.GS03="77016") },
			{ "DentiCal",MakeReceiver("DENTICAL",x => { x.SeparatorData="1D";x.ISA16="22";x.SeparatorSegment="1C"; }) },{ "EmdeonDental",MakeReceiver("0135WCH00") },{ "EMS",MakeReceiver("EMS") },
			{ "eTactics",MakeReceiver("ETACTICSINC") },{ "Inmediata",MakeReceiver("660610220") },{ "Lindsay",MakeReceiver("LTC") },{ "OfficeAlly",MakeReceiver("330897513") },{ "EDS",MakeReceiver("EDS") },
			{ "Passport",MakeReceiver("61129") },{ "Tesia",MakeReceiver("113504607") },{ "WashingtonMedicaid",MakeReceiver("77045",x => x.ISA02="00") },{ "Vyne",MakeReceiver("RSSLL") },
			{ "EmdeonMedical",MakeReceiver("133052274") },{ "NoDescription",MakeReceiver("RECEIVER1",x => x.Description="") },
		};

		private static Clearinghouse MakeReceiver(string isa08,Action<Clearinghouse>? action=null) {
			Clearinghouse clearinghouse=new Clearinghouse { Description="Sample Receiver",Eformat=ElectronicClaimFormat.x837D_5010_dental,CommBridge=EclaimsCommBridge.None,ExportPath="",Payors="",ISA02="",ISA04="",ISA05="ZZ",
				SenderTIN="991234567",ISA07="ZZ",ISA08=isa08,ISA15="T",GS03=isa08,SenderName="Sample Billing",SenderTelephone="5035550199",ISA16="",SeparatorData="",SeparatorSegment="",Password="",ResponsePath="",
				ClientProgram="",LoginID="",LocationID="" };
			action?.Invoke(clearinghouse);
			return clearinghouse;
		}

		private static JsonObject ToNode(Clearinghouse clearinghouse) {
			return new JsonObject { ["ISA02"]=clearinghouse.ISA02,["ISA05"]=clearinghouse.ISA05,["ISA07"]=clearinghouse.ISA07,["ISA08"]=clearinghouse.ISA08,["ISA15"]=clearinghouse.ISA15,["GS03"]=clearinghouse.GS03,
				["ISA16"]=clearinghouse.ISA16,["SeparatorData"]=clearinghouse.SeparatorData,["SeparatorSegment"]=clearinghouse.SeparatorSegment,["SenderTIN"]=clearinghouse.SenderTIN,["SenderName"]=clearinghouse.SenderName,
				["SenderTelephone"]=clearinghouse.SenderTelephone,["Description"]=clearinghouse.Description };
		}
		#endregion Receivers

		#region The cases
		private static long Num(string claim) => ClaimFileData.DictClaims[claim].ClaimNum;

		private static long ProcNum(string claim,int index=0) {
			return ClaimProcs.RefreshForClaim(Num(claim)).Where(x => x.ProcNum!=0).OrderBy(x => x.LineNumber).ElementAt(index).ProcNum;
		}

		private static Dictionary<PrefName,string> Cob(EclaimCobInsPaidBehavior eclaimCobInsPaidBehavior) {
			return new Dictionary<PrefName,string> { { PrefName.ClaimCobInsPaidBehavior,((int)eclaimCobInsPaidBehavior).ToString(CultureInfo.InvariantCulture) } };
		}

		private static List<ClaimFileCase> GetX12Cases() {
			List<ClaimFileCase> listCases=new List<ClaimFileCase>();
			foreach(string receiver in _dictReceivers.Keys.Where(x => x!="EmdeonMedical" && x!="NoDescription")) {
				listCases.Add(new ClaimFileCase("A-"+receiver,"A") { Receiver=receiver });
				listCases.Add(new ClaimFileCase("B-"+receiver,"B") { Receiver=receiver });
			}
			Dictionary<PrefName,string> dictSeparate=new Dictionary<PrefName,string> { { PrefName.EclaimsSeparateTreatProv,"1" } };
			foreach(string receiver in new[] { "Standard","EmdeonMedical" }) {
				listCases.Add(new ClaimFileCase("D-"+receiver,"D") { Receiver=receiver,MedType=EnumClaimMedType.Institutional,Settings=dictSeparate });
			}
			foreach(string receiver in new[] { "Standard","EmdeonMedical","ClaimConnect" }) {
				listCases.Add(new ClaimFileCase("C-"+receiver,"C") { Receiver=receiver,MedType=EnumClaimMedType.Medical,Settings=dictSeparate });
			}
			foreach(string receiver in new[] { "Standard","Apex","Tesia" }) {
				listCases.Add(new ClaimFileCase("A-no-payer-id-"+receiver,"A") { Receiver=receiver,FuncChanged=() => new (string,long,string,object)[] { ("carrier",ClaimFileData.CarrierNumFirst,"ElectID","") } });
			}
			foreach(string receiver in new[] { "Standard","Apex","ClaimConnect" }) {
				listCases.Add(new ClaimFileCase("B-paid-by-claim-"+receiver,"B") { Receiver=receiver,Settings=Cob(EclaimCobInsPaidBehavior.ClaimLevel) });
				listCases.Add(new ClaimFileCase("B-paid-by-procedure-"+receiver,"B") { Receiver=receiver,Settings=Cob(EclaimCobInsPaidBehavior.ProcedureLevel) });
			}
			//Two billing providers; each of the first two claims was treated at a place with a provider of its own, the third in the practice's.
			listCases.Add(new ClaimFileCase("Batch","A","B","T") { FuncChanged=() => new (string,long,string,object)[] {
				("claim",Num("A"),"PlaceService",(int)PlaceOfService.OutpatHospital),("claim",Num("A"),"ProvBill",ClaimFileData.ProvNumOther),
				("procedurelog",ProcNum("A"),"SiteNum",ClaimFileData.SiteNumA),("procedurelog",ProcNum("B"),"SiteNum",ClaimFileData.SiteNumB) } });
			listCases.Add(new ClaimFileCase("Ortho","Ortho"));
			listCases.Add(new ClaimFileCase("Prosthesis-replaced","Prosthesis"));
			listCases.Add(new ClaimFileCase("Predetermination","Predetermination"));
			listCases.Add(new ClaimFileCase("Outside-lab","C") { MedType=EnumClaimMedType.Medical,Settings=dictSeparate,FuncChanged=() => new (string,long,string,object)[] { ("claim",Num("C"),"IsOutsideLab",1) } });
			foreach((string claim,EnumClaimMedType medType) in new[] { ("C",EnumClaimMedType.Medical),("D",EnumClaimMedType.Institutional) }) {
				listCases.Add(new ClaimFileCase(claim+"-no-license",claim) { MedType=medType,Settings=dictSeparate,
					FuncChanged=() => new (string,long,string,object)[] { ("providerclinic",ProviderClinics.GetOne(ClaimFileData.ProvNumLee,0).ProviderClinicNum,"StateLicense","") } });
			}
			//What a segment can't be without isn't there: the segment is left out.
			listCases.Add(new ClaimFileCase("A-billing-no-phone","A") { Settings=new Dictionary<PrefName,string> { { PrefName.UseBillingAddressOnClaims,"1" },{ PrefName.PracticeBillingAddress,"7 Billing Way" },
				{ PrefName.PracticeBillingCity,"Billton" },{ PrefName.PracticeBillingST,"OR" },{ PrefName.PracticeBillingZip,"97014-0014" },{ PrefName.PracticeBillingPhone,"" } } });
			listCases.Add(new ClaimFileCase("A-pay-to-blank","A") { Settings=new Dictionary<PrefName,string> { { PrefName.PracticePayToAddress,"  " } } });
			listCases.Add(new ClaimFileCase("A-no-description","A") { Receiver="NoDescription" });
			listCases.Add(new ClaimFileCase("A-billing-no-first-line","A") { Settings=new Dictionary<PrefName,string> { { PrefName.UseBillingAddressOnClaims,"1" },{ PrefName.PracticeBillingAddress2,"7 Billing Way" },
				{ PrefName.PracticeBillingCity,"Billton" },{ PrefName.PracticeBillingST,"OR" },{ PrefName.PracticeBillingZip,"97014-0014" },{ PrefName.PracticeBillingPhone,"5035550140" } } });
			listCases.Add(new ClaimFileCase("A-pay-to-no-zip","A") { Settings=new Dictionary<PrefName,string> { { PrefName.PracticePayToAddress,"1 Pay Way" },{ PrefName.PracticePayToCity,"Payton" },{ PrefName.PracticePayToST,"OR" } } });
			foreach(string claim in new[] { "A","B" }) {//the claim's own insurance, and the other one
				listCases.Add(new ClaimFileCase(claim+"-no-carrier-name",claim) { FuncChanged=() => new (string,long,string,object)[] { ("carrier",ClaimFileData.CarrierNumFirst,"CarrierName","") } });
			}
			listCases.Add(new ClaimFileCase("A-replacement-left-over","A") { FuncChanged=() => new (string,long,string,object)[] { ("procedurelog",ProcNum("A",1),"Prosthesis","R") } });
			listCases.Add(new ClaimFileCase("D-no-code","D") { MedType=EnumClaimMedType.Institutional,Settings=dictSeparate,FuncChanged=() => new (string,long,string,object)[] {
				("claimproc",ClaimProcs.RefreshForClaim(Num("D")).Single(x => x.ProcNum==ProcNum("D",1)).ClaimProcNum,"CodeSent","") } });
			listCases.Add(new ClaimFileCase("B-no-attachment-number","B") { FuncChanged=() => new (string,long,string,object)[] { ("claim",Num("B"),"AttachmentID","") } });
			listCases.Add(new ClaimFileCase("B-note-80","B") { FuncChanged=() => new (string,long,string,object)[] { ("claim",Num("B"),"ClaimNote",new string('N',69)+"\r\n") } });
			listCases.Add(new ClaimFileCase("B-note-lines","B") { FuncChanged=() => new (string,long,string,object)[] { ("claim",Num("B"),"ClaimNote",
				"The first line of a synthetic note.\r\nThe second line has more words than the first piece of eighty characters can take.\r\nThe third.") } });
			foreach((string claim,EnumClaimMedType medType) in new[] { ("B",EnumClaimMedType.Dental),("C",EnumClaimMedType.Medical),("D",EnumClaimMedType.Institutional) }) {
				listCases.Add(new ClaimFileCase(claim+"-line-note",claim) { MedType=medType,Settings=medType==EnumClaimMedType.Dental ? new Dictionary<PrefName,string>() : dictSeparate,
					FuncChanged=() => new (string,long,string,object)[] { ("procedurelog",ProcNum(claim),"ClaimNote","First line.\r\n\r\nThird\tline.\nLast one.") } });
			}
			listCases.Add(new ClaimFileCase("B-signs-only","B") { Settings=dictSeparate,FuncChanged=() => new (string,long,string,object)[] { ("claim",Num("B"),"PreAuthString","**"),("claim",Num("B"),"RefNumString","~"),
				("claim",Num("B"),"PriorAuthorizationNumber",":*"),("providerclinic",ProviderClinics.GetOne(ClaimFileData.ProvNumLee,0).ProviderClinicNum,"StateLicense","**") } });
			Dictionary<PrefName,string> dictOrderingNoPhone=new Dictionary<PrefName,string> { { PrefName.EclaimsSeparateTreatProv,"1" },{ PrefName.ClaimMedProvTreatmentAsOrdering,"1" },{ PrefName.PracticePhone,"" } };
			listCases.Add(new ClaimFileCase("C-ordering-no-phone","C") { MedType=EnumClaimMedType.Medical,Settings=dictOrderingNoPhone });
			listCases.Add(new ClaimFileCase("C-ordering-no-name","C") { MedType=EnumClaimMedType.Medical,Settings=dictSeparate,FuncChanged=() => new (string,long,string,object)[] {
				("provider",ClaimFileData.ProvNumOther,"LName",""),("provider",ClaimFileData.ProvNumOther,"IsNotPerson",0),("claim",Num("C"),"ProvOrderOverride",ClaimFileData.ProvNumOther) } });
			listCases.Add(new ClaimFileCase("C-line-icd9","C") { MedType=EnumClaimMedType.Medical,Settings=dictSeparate,FuncChanged=() => new (string,long,string,object)[] {
				("procedurelog",ProcNum("C",1),"IcdVersion",9),("procedurelog",ProcNum("C",1),"DiagnosticCode","521.00") } });
			foreach((string claim,EnumClaimMedType medType) in new[] { ("C",EnumClaimMedType.Medical),("D",EnumClaimMedType.Institutional) }) {
				listCases.Add(new ClaimFileCase(claim+"-replacement-no-date",claim) { MedType=medType,Settings=dictSeparate,FuncChanged=() => new (string,long,string,object)[] { ("procedurelog",ProcNum(claim),"Prosthesis","R") } });
				listCases.Add(new ClaimFileCase(claim+"-replacement",claim) { MedType=medType,Settings=dictSeparate,FuncChanged=() => new (string,long,string,object)[] {
					("procedurelog",ProcNum(claim),"Prosthesis","R"),("procedurelog",ProcNum(claim),"DateOriginalProsth","2015-01-20") } });
			}
			return listCases;
		}
		#endregion The cases

		#region The rig
		[TestInitialize]
		public void TestInitialize() {
			ClaimFormDb.Begin();
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;//the program's own connections, on this database
			foreach((PrefName prefName,string value) in ClaimFileData.DictPrefs) {//another class of this assembly may have changed one
				Prefs.UpdateString(prefName,value);
			}
			ClaimFileData.Seed();
			Cache.Refresh(InvalidType.AllLocal);
		}

		[TestCleanup]
		public void TestCleanup() {
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;
			ClaimFormDb.UseUsEnglish();
		}

		private static string Folder {
			get {
				DirectoryInfo? directoryInfo=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
				while(directoryInfo!=null && !File.Exists(Path.Combine(directoryInfo.FullName,"tests","M2CLAIMFORMTests","M2CLAIMFORMTests.csproj"))) {
					directoryInfo=directoryInfo.Parent;
				}
				return Path.Combine(directoryInfo?.FullName??throw new DirectoryNotFoundException("The source tree."),"tests","M2CLAIMFORMTests","ClaimFiles");
			}
		}

		///<summary>Compares with the file of that name, or writes it; adds what is wrong to listProblems.</summary>
		private static void Check(string fileName,string text,List<string> listProblems) {
			string path=Path.Combine(Folder,fileName);
			byte[] arrayBytes=new UTF8Encoding(false).GetBytes(text);
			if(Environment.GetEnvironmentVariable(ENV_RECORD)=="1") {
				Directory.CreateDirectory(Folder);
				File.WriteAllBytes(path,arrayBytes);
				return;
			}
			if(!File.Exists(path)) {
				listProblems.Add(fileName+" is missing.");
				return;
			}
			if(File.ReadAllBytes(path).SequenceEqual(arrayBytes)) {
				return;
			}
			string[] arrayExpected=File.ReadAllText(path).Split('\n');
			string[] arrayActual=text.Split('\n');
			int line=Enumerable.Range(0,Math.Max(arrayExpected.Length,arrayActual.Length)).First(x => x>=arrayExpected.Length || x>=arrayActual.Length || arrayExpected[x]!=arrayActual[x]);
			listProblems.Add(fileName+", line "+(line+1)+": \""+(line<arrayActual.Length ? arrayActual[line].Trim() : "(none)")+"\", expected \""+(line<arrayExpected.Length ? arrayExpected[line].Trim() : "(none)")+"\"");
		}

		private static void Finish(List<string> listProblems) {
			Assert.AreEqual("",string.Join("\n",listProblems));
			if(Environment.GetEnvironmentVariable(ENV_RECORD)=="1") {
				Assert.Inconclusive("Recorded.");
			}
		}

		///<summary>With the case's settings and values, which are put back afterwards.</summary>
		private static void InCase(ClaimFileCase claimFileCase,Action action) {
			(string Table,long Key,string Column,object Value)[] arrayChanged=claimFileCase.FuncChanged();
			List<string> listCommandsBack=new List<string>();
			List<(string What,string Value,string Command)> listChecks=new List<(string,string,string)>();
			Dictionary<PrefName,string> dictSettingsBack=claimFileCase.Settings.Keys.ToDictionary(x => x,x => PrefC.GetString(x));
			try {
				foreach((PrefName prefName,string value) in claimFileCase.Settings) {
					Prefs.UpdateString(prefName,value);
				}
				foreach((string table,long key,string column,object value) in arrayChanged) {
					string keyColumn=DataCore.GetTable("SELECT * FROM "+table+" LIMIT 0").Columns[0].ColumnName;
					string where=" WHERE "+keyColumn+"="+POut.Long(key);
					//As the database writes it: a date in this computer's form would come back as no date.
					string valueBefore=DataCore.GetScalar("SELECT CAST("+column+" AS CHAR) FROM "+table+where);
					string whereBack=column==keyColumn ? " WHERE "+keyColumn+"="+POut.Long(Convert.ToInt64(value,CultureInfo.InvariantCulture)) : where;
					listChecks.Add((table+"."+column+" of "+key,valueBefore,"SELECT CAST("+column+" AS CHAR) FROM "+table+where));
					listCommandsBack.Add("UPDATE "+table+" SET "+column+"='"+POut.String(valueBefore)+"'"+whereBack);
					DataCore.NonQ("UPDATE "+table+" SET "+column+"='"+POut.String(Convert.ToString(value,CultureInfo.InvariantCulture)!)+"'"+where);
				}
				Cache.Refresh(InvalidType.AllLocal);
				action();
			}
			finally {
				listCommandsBack.AsEnumerable().Reverse().ToList().ForEach(x => DataCore.NonQ(x));
				foreach((PrefName prefName,string value) in dictSettingsBack) {
					Prefs.UpdateString(prefName,value);
				}
				Cache.Refresh(InvalidType.AllLocal);
				listChecks.ForEach(x => Assert.AreEqual(x.Value,DataCore.GetScalar(x.Command),x.What+" is not what it was: the cases after this one would have other rows."));
			}
		}

		private static string WriteInput(ClaimFileCase claimFileCase,bool isX12=true,string culture="") {
			JsonObject jsonObject=new JsonObject { ["Rows"]="Rows.json",["Claims"]=new JsonArray(claimFileCase.Claims.Select(x => (JsonNode)JsonValue.Create(x)).ToArray()),["BatchNum"]=BATCH_NUM };
			if(isX12) {
				jsonObject["MedType"]=claimFileCase.MedType.ToString();
				jsonObject["Receiver"]=ToNode(_dictReceivers[claimFileCase.Receiver]);
			}
			if(culture!="") {
				jsonObject["Culture"]=culture;
			}
			if(claimFileCase.Settings.Count>0) {
				jsonObject["Settings"]=new JsonObject(claimFileCase.Settings.Select(x => KeyValuePair.Create(x.Key.ToString(),(JsonNode?)JsonValue.Create(x.Value))));
			}
			(string Table,long Key,string Column,object Value)[] arrayChanged=claimFileCase.FuncChanged();
			if(arrayChanged.Length>0) {
				jsonObject["Changed"]=new JsonArray(arrayChanged.Select(x => (JsonNode)new JsonObject { ["Table"]=x.Table,["Key"]=x.Key,["Column"]=x.Column,["Value"]=Convert.ToString(x.Value,CultureInfo.InvariantCulture) }).ToArray());
			}
			return jsonObject.ToJsonString(ClaimFileData.Options);
		}

		private static List<ClaimSendQueueItem> GetQueue(params string[] arrayClaims) {
			return arrayClaims.Select(x => Claims.GetQueueList(Num(x),0,0).Single()).ToList();
		}

		///<summary>The moment at which the batch is written (ISA09, ISA10, GS04, GS05, BHT04, BHT05) as tokens, for any separator.</summary>
		private static string WithoutTheMoment(string batch) {
			string[] arrayLines=batch.Split(_arrayTerminators,StringSplitOptions.None);
			char separator=batch[3];
			foreach((string segment,int first,int last) in new[] { ("ISA",9,10),("GS",4,5),("BHT",4,5) }) {
				int idxLine=Array.FindIndex(arrayLines,x => x.StartsWith(segment+separator,StringComparison.Ordinal));
				string[] arrayElements=arrayLines[idxLine].Split(separator);
				for(int i=first;i<=last;i++) {
					arrayElements[i]="@"+segment+i.ToString("00",CultureInfo.InvariantCulture)+"@"+(i==arrayElements.Length-1 ? arrayElements[i].Substring(arrayElements[i].Length-1) : "");
				}
				arrayLines[idxLine]=string.Join(separator,arrayElements);
			}
			return string.Join("\r\n",arrayLines);
		}

		private static string MakeBatch(ClaimFileCase claimFileCase) {
			return x837Controller.GenerateBatch(_dictReceivers[claimFileCase.Receiver],GetQueue(claimFileCase.Claims),BATCH_NUM,claimFileCase.MedType);
		}

		///<summary>The segments of one case, without their terminator.</summary>
		private static List<string> GetSegments(string nameCase) {
			List<string> listSegments=new List<string>();
			ClaimFileCase claimFileCase=GetX12Cases().Single(x => x.Name==nameCase);
			InCase(claimFileCase,() => listSegments=MakeBatch(claimFileCase).Split(_arrayTerminators,StringSplitOptions.RemoveEmptyEntries).Select(x => x.TrimEnd('~')).ToList());
			return listSegments;
		}
		#endregion The rig

		#region The files
		[TestMethod]
		public void TheRows_AreThoseOfTheFiles() {
			List<string> listProblems=new List<string>();
			Check("Rows.json",ClaimFileData.WriteRows(),listProblems);
			Finish(listProblems);
		}

		[TestMethod]
		public void X12_5010_EachReceiver_ByteForByte() {
			List<string> listProblems=new List<string>();
			foreach(ClaimFileCase claimFileCase in GetX12Cases()) {
				Check(claimFileCase.Name+".json",WriteInput(claimFileCase),listProblems);
				InCase(claimFileCase,() => Check(claimFileCase.Name+".txt",WithoutTheMoment(MakeBatch(claimFileCase)),listProblems));
			}
			Finish(listProblems);
		}

		private static void InFolder(Action<string> action) {
			string folder=Directory.CreateTempSubdirectory("OpmsClaimFiles").FullName;
			try {
				action(folder);
			}
			finally {
				Directory.Delete(folder,recursive:true);
			}
		}

		///<summary>Each file in the order in which it was written, with its name in a line above it.</summary>
		private static string JoinFiles(string folder,IEnumerable<string> fileNames) {
			return string.Concat(fileNames.Select(x => "== "+x+"\r\n"+File.ReadAllText(Path.Combine(folder,x))));
		}

		[TestMethod]
		public void Renaissance_ByteForByte() {
			List<string> listProblems=new List<string>();
			foreach(ClaimFileCase claimFileCase in new[] { new ClaimFileCase("Renaissance-A","A"),new ClaimFileCase("Renaissance-eleven","Eleven"),new ClaimFileCase("Renaissance-preauthorization","PreauthAll"),
				new ClaimFileCase("Renaissance-batch","A","B") })
			{
				Check(claimFileCase.Name+".json",WriteInput(claimFileCase,isX12:false),listProblems);
				InFolder(folder => {
					Clearinghouse clearinghouse=MakeReceiver("",x => x.ExportPath=folder+Path.DirectorySeparatorChar);
					using FormClaimFormItemEdit formClaimFormItemEdit=new FormClaimFormItemEdit();
					Assert.AreEqual("Sent",Renaissance.SendBatch(clearinghouse,GetQueue(claimFileCase.Claims),BATCH_NUM,formClaimFormItemEdit,FormClaimPrint.FillRenaissance,new ClaimLaunchReport(),out string error),error);
					Check(claimFileCase.Name+".txt",JoinFiles(folder,Directory.GetFiles(folder).Select(x => Path.GetFileName(x)).OrderBy(x => x,StringComparer.Ordinal)),listProblems);
				});
			}
			Finish(listProblems);
		}

		[TestMethod]
		public void Dutch_ByteForByte_InBothCultures() {
			List<string> listProblems=new List<string>();
			foreach(string culture in new[] { "en-US","nl-NL" }) {
				ClaimFileCase claimFileCase=new ClaimFileCase("Dutch-"+culture,"Dutch");
				Check(claimFileCase.Name+".json",WriteInput(claimFileCase,isX12:false,culture:culture),listProblems);
				InFolder(folder => {
					List<ClaimSendQueueItem> listQueueItems=GetQueue("Dutch");
					Thread.CurrentThread.CurrentCulture=new CultureInfo(culture);
					DateTimeOD.NormalizeApplicationShortDateFormat();
					Assert.AreEqual("Sent",Dutch.SendBatch(MakeReceiver("",x => x.ExportPath=folder),listQueueItems,BATCH_NUM,new ClaimLaunchReport(),out string error),error);
					Check(claimFileCase.Name+".txt",JoinFiles(folder,new[] { "claims"+Num("Dutch")+".txt" }),listProblems);
				});
				ClaimFormDb.UseUsEnglish();
			}
			Finish(listProblems);
		}

		///<summary>What Send Claims says is missing, and warns of.</summary>
		[TestMethod]
		public void WhatIsMissing_WordForWord() {
			List<string> listProblems=new List<string>();
			long GetPlanNum(string claim) => ClaimFileData.DictClaims[claim].PlanNum;
			foreach(ClaimFileCase claimFileCase in new[] {
				new ClaimFileCase("Missing-digits-in-names","A") { Receiver="EmdeonMedical",FuncChanged=() => new (string,long,string,object)[] {
					("claim",Num("A"),"ProvBill",ClaimFileData.ProvNumDana),("provider",ClaimFileData.ProvNumDana,"LName","Sample 1"),("provider",ClaimFileData.ProvNumDana,"FName","Dana 2"),
					("provider",ClaimFileData.ProvNumDana,"MI","R3") } },
				new ClaimFileCase("Missing-person-as-place","A") { Receiver="ClaimConnect",FuncChanged=() => new (string,long,string,object)[] {
					("claim",Num("A"),"ProvBill",ClaimFileData.ProvNumDana),("claim",Num("A"),"PlaceService",(int)PlaceOfService.OutpatHospital) } },
				new ClaimFileCase("Missing-commercial-to-DentiCal","A") { Receiver="DentiCal" },
				new ClaimFileCase("Missing-dependent-to-DentiCal","B") { Receiver="DentiCal",FuncChanged=() => new (string,long,string,object)[] {
					("insplan",GetPlanNum("B"),"FilingCode",ClaimFileData.InsFilingCodeNumMedicaid) } },
			}) {
				Check(claimFileCase.Name+".json",WriteInput(claimFileCase),listProblems);
				InCase(claimFileCase,() => {
					ClaimSendQueueItem claimSendQueueItem=GetQueue(claimFileCase.Claims).Single();
					X837_5010.Validate(_dictReceivers[claimFileCase.Receiver],claimSendQueueItem);
					Check(claimFileCase.Name+".txt","MissingData: "+claimSendQueueItem.MissingData+"\r\nWarnings: "+claimSendQueueItem.Warnings+"\r\n",listProblems);
				});
			}
			ClaimSendQueueItem claimSendQueueItemDutch=null!;
			ClaimFileCase claimFileCaseDutch=new ClaimFileCase("Missing-Dutch-house-number","Dutch") { FuncChanged=() => new (string,long,string,object)[] { ("patient",ClaimFileData.DictClaims["Dutch"].PatNum,"Address","Voorbeeldstraat") } };
			Check(claimFileCaseDutch.Name+".json",WriteInput(claimFileCaseDutch,isX12:false),listProblems);
			InCase(claimFileCaseDutch,() => {
				claimSendQueueItemDutch=GetQueue("Dutch").Single();
				Dutch.GetMissingData(claimSendQueueItemDutch);
			});
			Check(claimFileCaseDutch.Name+".txt","MissingData: "+claimSendQueueItemDutch.MissingData+"\r\nWarnings: "+claimSendQueueItemDutch.Warnings+"\r\n",listProblems);
			Finish(listProblems);
		}
		#endregion The files

		#region Faults that were corrected before the files were recorded
		///<summary>A claim without a place of its own got the place of the claim before it in the batch.</summary>
		[TestMethod]
		public void Batch_EachClaimHasItsOwnPlace() {
			List<string> listSegments=GetSegments("Batch");
			List<string> listPlaces=listSegments.Where(x => x.StartsWith("CLM*") || x.StartsWith("NM1*77*")).Select(x => x.StartsWith("CLM*") ? "claim" : x.Split('*')[3]).ToList();
			CollectionAssert.AreEqual(new[] { "claim","NORTH SAMPLE HOSPITAL","claim","SOUTH SAMPLE HOSPITAL","claim" },listPlaces);
		}

		///<summary>What the other insurance paid for is the claim's own line: the same kind of code, the code that is sent, and for a hospital its revenue code.</summary>
		[TestMethod]
		public void OtherInsurancesPayment_NamesTheLineAsTheClaimDoes() {
			Assert.AreEqual("AD:Z0001*",GetSegments("B-Standard").First(x => x.StartsWith("SVD*")).Split(new[] { '*' },4)[3].Substring(0,9));
			CollectionAssert.AreEqual(new[] { "SVD","ZZ103","60.00","HC:10001","","1" },GetSegments("C-Standard").First(x => x.StartsWith("SVD*")).Split('*'));
			CollectionAssert.AreEqual(new[] { "SVD","ZZ103","60.00","HC:10001","0999","1" },GetSegments("D-Standard").First(x => x.StartsWith("SVD*")).Split('*'));
		}

		///<summary>With a suffix, five characters go to a dental payer, on the line and in what the other insurance paid for.</summary>
		[TestMethod]
		public void OtherInsurancesPayment_HasTheCodeThatIsSent() {
			ClaimFileCase claimFileCase=new ClaimFileCase("","B");
			long claimProcNum=ClaimProcs.RefreshForClaim(Num("B")).First(x => x.ProcNum==ProcNum("B")).ClaimProcNum;
			claimFileCase.FuncChanged=() => new (string,long,string,object)[] { ("claimproc",claimProcNum,"CodeSent","Z0009.1") };
			InCase(claimFileCase,() => {
				string batch=MakeBatch(claimFileCase);
				StringAssert.Contains(batch,"SV3*AD:Z0009*");
				StringAssert.Contains(batch,"*AD:Z0009**");
				Assert.IsFalse(batch.Contains("Z0001"),batch);
			});
		}

		///<summary>The line's own treating provider (82), and the provider of the outside service (QB).</summary>
		[TestMethod]
		public void OutsideLab_IsAPurchasedService() {
			List<string> listSegments=GetSegments("Outside-lab");
			int idxLine=listSegments.IndexOf("LX*3");
			List<string> listProviders=listSegments.Skip(idxLine).Where(x => x.StartsWith("NM1*")).Select(x => x.Split('*')[1]).ToList();
			CollectionAssert.AreEqual(new[] { "82","QB" },listProviders);
			Assert.AreEqual("NM1*QB*1******XX*1000000012",listSegments.Skip(listSegments.IndexOf("LX*1")).First(x => x.StartsWith("NM1*")),"The number alone: a name is not used in this loop.");
		}

		[TestMethod]
		public void AProviderOfALineWithoutALicense_HasNoSegmentForIt() {
			foreach(string claim in new[] { "C","D" }) {
				List<string> listSegments=GetSegments(claim+"-no-license");
				Assert.AreEqual(1,listSegments.Count(x => x.StartsWith("NM1*82*1*EXAMPLE*LEE*",StringComparison.Ordinal)),claim+": the line's own provider");
				Assert.AreEqual("",string.Join("|",listSegments.Where(x => x.StartsWith("REF*0B",StringComparison.Ordinal))),claim);
				Assert.AreEqual(1,GetSegments(claim+"-Standard").Count(x => x=="REF*0B*LIC0020"),claim+": with a license");
			}
		}

		///<summary>No segment has an empty element that it can't be without, and none stands without the segment that it belongs to.</summary>
		[TestMethod]
		public void WhatASegmentCantBeWithout_IsNotThere_NorTheSegment() {
			foreach(ClaimFileCase claimFileCase in GetX12Cases()) {
				List<string> listSegments=File.ReadAllLines(Path.Combine(Folder,claimFileCase.Name+".txt")).Select(x => x.TrimEnd('~','\x1C')).ToList();
				foreach((string segment,int element) in new[] { ("PER",4),("PWK",6),("NTE",2),("N3",1),("REF",2),("DTP",3) }) {
					foreach(string text in listSegments.Where(x => x.StartsWith(segment,StringComparison.Ordinal) && !char.IsLetterOrDigit(x[segment.Length]))) {
						string[] arrayElements=text.Split(text[segment.Length]);
						Assert.IsTrue(arrayElements.Length>element && arrayElements[element].Trim()!="",claimFileCase.Name+": "+text);
					}
				}
				Assert.AreEqual("",string.Join("|",listSegments.Where(x => x.EndsWith("00010101",StringComparison.Ordinal))),claimFileCase.Name);
			}
		}

		///<summary>A referring provider isn't validated: without a number that is left, the name goes alone.</summary>
		[TestMethod]
		public void ANumberOfSignsOnly_IsNoNumber() {
			long referralNum=OpenPmsDentalBusiness.Crud.ReferralCrud.Insert(new Referral { LName="Reference",FName="Rae",MName="",NationalProvID="**",IsDoctor=true });
			ClaimFileCase claimFileCase=new ClaimFileCase("","A") { FuncChanged=() => new (string,long,string,object)[] { ("claim",Num("A"),"ReferringProv",referralNum) } };
			try {
				InCase(claimFileCase,() => StringAssert.Contains(MakeBatch(claimFileCase),"\r\nNM1*DN*1*REFERENCE*RAE~\r\n"));
			}
			finally {
				DataCore.NonQ("DELETE FROM referral WHERE ReferralNum="+POut.Long(referralNum));
				Cache.Refresh(InvalidType.AllLocal);
			}
		}

		///<summary>Held before it is sent, with the reason: what is empty here goes out in a segment that can't be without it.</summary>
		[TestMethod]
		[DataRow("B","subscriber","LName","","Subscriber Last Name")]
		[DataRow("B","otherSubscriber","LName","*","Other Insurance Subscriber Last Name")]
		[DataRow("B","patient","LName","","Patient Last Name")]
		[DataRow("A","claimproc","CodeSent","","Z0001 code sent to insurance")]
		[DataRow("A","billProv","LName","*","Billing Prov LName")]
		[DataRow("C","claimproc","CodeSent","  ","10001 code sent to insurance")]
		[DataRow("A","inssub","SubscriberID","-*-","Subscriber ID of Ava Q Sampleton at Sample Mutual Dental has no letter or digit")]
		[DataRow("B","otherInssub","SubscriberID","**","Subscriber ID of Ben T Sampleton at Sample Mutual Dental has no letter or digit")]
		[DataRow("D","procedurelog","RevCode","  ","proc1-RevenueCode")]
		[DataRow("A","claim","ClaimIdentifier","**","Claim identifier missing open Edit Claim window and save to fix")]
		[DataRow("Prosthesis","procedurelog","DateOriginalProsth","0001-01-01",
			"Z0003 is a replacement and needs its original date: enter the claim's Prior Date of Placement or the procedure's Original date")]
		public void AClaimWithoutWhatItNeeds_IsHeld(string name,string where,string column,string value,string missing) {
			Claim claim=ClaimFileData.DictClaims[name];
			(string table,long key)=where switch {
				"carrier" => ("carrier",ClaimFileData.CarrierNumFirst),
				"subscriber" => ("patient",InsSubs.GetOne(claim.InsSubNum).Subscriber),
				"otherSubscriber" => ("patient",InsSubs.GetOne(claim.InsSubNum2).Subscriber),
				"patient" => ("patient",claim.PatNum),
				"billProv" => ("provider",claim.ProvBill),
				"inssub" => ("inssub",claim.InsSubNum),
				"otherInssub" => ("inssub",claim.InsSubNum2),
				"claimproc" => ("claimproc",ClaimProcs.RefreshForClaim(claim.ClaimNum).Single(x => x.ProcNum==ProcNum(name)).ClaimProcNum),
				"procedurelog" => ("procedurelog",ProcNum(name)),
				_ => ("claim",claim.ClaimNum)
			};
			ClaimFileCase claimFileCase=new ClaimFileCase("",name);
			Assert.AreEqual("",GetMissing(claimFileCase));
			claimFileCase.FuncChanged=() => new (string,long,string,object)[] { (table,key,column,value) };
			Assert.AreEqual(missing,GetMissing(claimFileCase));
		}

		///<summary>The preference that sends the patient's own ID in the plan: that one is looked at, for the claim's insurance and for the other one.</summary>
		[TestMethod]
		public void ThePatientsOwnIdWithoutALetterOrDigit_HoldsTheClaim() {
			foreach((string name,bool isOther) in new[] { ("A",false),("B",false),("B",true) }) {
				Claim claim=ClaimFileData.DictClaims[name];
				PatPlan patPlan=PatPlans.Refresh(claim.PatNum).Single(x => x.InsSubNum==(isOther ? claim.InsSubNum2 : claim.InsSubNum));
				ClaimFileCase MakeCase(string patID) => new ClaimFileCase("",name) { Settings=new Dictionary<PrefName,string> { { PrefName.EclaimsSubscIDUsesPatID,"1" } },
					FuncChanged=() => new (string,long,string,object)[] { ("patplan",patPlan.PatPlanNum,"PatID",patID) } };
				Assert.AreEqual("",GetMissing(MakeCase("PAT-1")));
				Assert.AreEqual("Optional Patient ID of "+(name=="A" ? "Ava Q Sampleton at Sample Mutual Dental" : "Ben T Sampleton at "+(isOther ? "Sample Mutual Dental" : "Example Benefit Trust"))
					+" has no letter or digit",GetMissing(MakeCase("**")));
			}
		}

		///<summary>On the procedure or the claim, a provider of the practice or a referral.</summary>
		[TestMethod]
		public void AnOrderingProviderWithoutALastName_HoldsAMedicalClaim() {
			string GetWith(string table,long key,string column,long value,params (string,long,string,object)[] arrayMore) {
				return GetMissing(new ClaimFileCase("","C") { FuncChanged=() => arrayMore.Prepend((table,key,column,value)).ToArray() });
			}
			(string,long,string,object)[] arrayProvider=new (string,long,string,object)[] { ("provider",ClaimFileData.ProvNumOther,"IsNotPerson",0),("provider",ClaimFileData.ProvNumOther,"FName","Pat"),
				("provider",ClaimFileData.ProvNumOther,"LName","*") };
			Assert.AreEqual("Ordering prov OTHER LName for proc 10001",GetWith("procedurelog",ProcNum("C"),"ProvOrderOverride",ClaimFileData.ProvNumOther,arrayProvider));
			Assert.AreEqual("Ordering prov OTHER LName for proc 10001, Ordering prov OTHER LName for proc ZZ901, Ordering prov OTHER LName for proc ZZ901",
				GetWith("claim",Num("C"),"ProvOrderOverride",ClaimFileData.ProvNumOther,arrayProvider));
			long referralNum=OpenPmsDentalBusiness.Crud.ReferralCrud.Insert(new Referral { LName="**",FName="Rae",MName="",NationalProvID="1000000061",IsDoctor=true });
			try {
				StringAssert.Matches(GetWith("procedurelog",ProcNum("C"),"OrderingReferralNum",referralNum),new System.Text.RegularExpressions.Regex("^Ordering prov Referral: Rae.* LName for proc 10001$"));
				StringAssert.Matches(GetWith("claim",Num("C"),"OrderingReferralNum",referralNum),new System.Text.RegularExpressions.Regex("^(Ordering prov Referral: Rae[^,]* LName for proc [^,]*(, |$)){3}$"));
			}
			finally {
				DataCore.NonQ("DELETE FROM referral WHERE ReferralNum="+POut.Long(referralNum));
				Cache.Refresh(InvalidType.AllLocal);
			}
		}

		private static string GetMissing(ClaimFileCase claimFileCase) => Validate(claimFileCase).missing;

		private static (string missing,string warnings) Validate(ClaimFileCase claimFileCase) {
			(string,string) result=("","");
			InCase(claimFileCase,() => {
				ClaimSendQueueItem claimSendQueueItem=GetQueue(claimFileCase.Claims).Single();
				X837_5010.Validate(_dictReceivers[claimFileCase.Receiver],claimSendQueueItem);
				//claim A has no flag at all, which counts as paperwork without a number
				result=(claimSendQueueItem.MissingData,string.Join(",",claimSendQueueItem.Warnings.Split(',').Where(x => x!="Attachment ID missing")));
			});
			return result;
		}

		///<summary>These are sent all the same, as they always were: the file has something in the place of what is missing, or nothing.</summary>
		[TestMethod]
		public void AClaimThatCanDoWithoutIt_IsWarnedOf_AndNotHeld() {
			foreach((string nameCase,string warning) in new[] {
				("A-no-carrier-name","Carrier Name is missing: its payer ID is sent as the name"),
				("B-no-carrier-name","Other Insurance Carrier Name is missing: its payer ID is sent as the name"),
				("A-pay-to-no-zip","Practice Pay To zip is missing and is left out"),
				("A-replacement-left-over","Z0002 #30 is marked as a replacement but isn't a prosthesis: it is sent without the mark. Open the procedure and save it to take the mark away"),
				("D-no-code","ZZ901 has no code sent to insurance: the revenue code is sent alone"),
				("A-no-description","") })
			{
				ClaimFileCase claimFileCase=GetX12Cases().Single(x => x.Name==nameCase);
				Assert.AreEqual(("",warning),Validate(claimFileCase),nameCase);
			}
		}

		[TestMethod]
		public void ThePracticesPayToAddress_NeedsNineDigits_AndSpacesAreNone() {
			Dictionary<PrefName,string> MakeSettings(string address,string zip) => new Dictionary<PrefName,string> { { PrefName.PracticePayToAddress,address },{ PrefName.PracticePayToCity,"Payton" },
				{ PrefName.PracticePayToST,"OR" },{ PrefName.PracticePayToZip,zip } };
			foreach(string zip in new[] { "97013","97013-" }) {
				Assert.AreEqual("Practice Pay To zip must contain nine digits",GetMissing(new ClaimFileCase("","A") { Settings=MakeSettings("1 Pay Way",zip) }),zip);
			}
			foreach(string zip in new[] { "97013-0013","970130013","" }) {
				Assert.AreEqual("",GetMissing(new ClaimFileCase("","A") { Settings=MakeSettings("1 Pay Way",zip) }),zip);
			}
			Assert.AreEqual("",GetMissing(new ClaimFileCase("","A") { Settings=MakeSettings("  ","") }));
		}

		[TestMethod]
		public void ThePracticesAddress_OfSignsOnly_HoldsTheClaim() {
			foreach(string address in new[] { "**"," ~ ","" }) {
				Assert.AreEqual("Practice Address",GetMissing(new ClaimFileCase("","A") { Settings=new Dictionary<PrefName,string> { { PrefName.PracticeAddress,address } } }),address);
				Assert.AreEqual("Practice Billing Address",GetMissing(new ClaimFileCase("","A") { Settings=new Dictionary<PrefName,string> { { PrefName.UseBillingAddressOnClaims,"1" },
					{ PrefName.PracticeBillingAddress,address },{ PrefName.PracticeBillingCity,"Billton" },{ PrefName.PracticeBillingST,"OR" },{ PrefName.PracticeBillingZip,"97014-0014" } } }),address);
			}
		}

		[TestMethod]
		public void AClinicsAddresses_HoldTheClaim() {
			InClinic(clinic => clinic.Address="**",claimFileCase => Assert.AreEqual("Clinic Address",GetMissing(claimFileCase)));
			InClinic(clinic => { clinic.PayToZip="";clinic.PayToAddress="1 Pay Way"; },claimFileCase => {
				Assert.AreEqual(("","Clinic Pay To zip is missing and is left out"),Validate(claimFileCase));
				InCase(claimFileCase,() => StringAssert.Contains(MakeBatch(claimFileCase),"\r\nN4*PAYTON*OR~\r\n"));
			});
			InClinic(clinic => { clinic.UseBillAddrOnClaims=true;clinic.BillingAddress="**";clinic.BillingAddress2="7 Billing Way";clinic.BillingCity="Billton";clinic.BillingState="OR";clinic.BillingZip="97014-0014"; },claimFileCase => {
				Assert.AreEqual(("Clinic Billing Address",""),Validate(claimFileCase));//the writer's own safeguard stays
				InCase(claimFileCase,() => StringAssert.Contains(MakeBatch(claimFileCase),"\r\nN3*7 BILLING WAY~\r\n"));
			});
			InClinic(clinic => { clinic.UseBillAddrOnClaims=true;clinic.BillingCity="Billton";clinic.BillingState="OR";clinic.BillingZip="97014-0014"; },
				claimFileCase => Assert.AreEqual("Clinic Billing Address",GetMissing(claimFileCase)));
			InClinic(clinic => { clinic.PayToAddress="  ";clinic.PayToCity="";clinic.PayToState="";clinic.PayToZip=""; },claimFileCase => {
				Assert.AreEqual("",GetMissing(claimFileCase));
				InCase(claimFileCase,() => Assert.IsFalse(MakeBatch(claimFileCase).Contains("NM1*87*")));
			});
		}

		///<summary>Claim A in a clinic, which is gone afterwards.</summary>
		private static void InClinic(Action<Clinic> actionChange,Action<ClaimFileCase> action) {
			Clinic clinic=new Clinic { Abbr="North",Description="North",Address="1 North Way",Address2="",City="Northton",State="OR",Zip="97011-0011",Phone="5035550130",PayToAddress=new string('A',50)+"BCDEFGHIJ",PayToAddress2="",PayToCity="Payton",
				PayToState="OR",PayToZip="97013-0013",BillingAddress="",BillingAddress2="",BillingCity="",BillingState="",BillingZip="",BankNumber="",Fax="",MedLabAccountNum="",SchedNote="",TimeZone="" };
			actionChange(clinic);
			clinic.ClinicNum=OpenPmsDentalBusiness.Crud.ClinicCrud.Insert(clinic);
			ClaimFileCase claimFileCase=new ClaimFileCase("","A") { Settings=new Dictionary<PrefName,string> { { PrefName.EasyNoClinics,"0" } },
				FuncChanged=() => new (string,long,string,object)[] { ("claim",Num("A"),"ClinicNum",clinic.ClinicNum) } };
			try {
				action(claimFileCase);
			}
			finally {
				DataCore.NonQ("DELETE FROM clinic WHERE ClinicNum="+POut.Long(clinic.ClinicNum));
				Cache.Refresh(InvalidType.AllLocal);
			}
		}

		[TestMethod]
		public void PayToAddressOfAClinic_IsCutAt55() {
			InClinic(_ => { },claimFileCase => InCase(claimFileCase,() => StringAssert.Contains(MakeBatch(claimFileCase),"\r\nN3*"+new string('A',50)+"BCDEF~\r\n")));
		}

		[TestMethod]
		public void DutchPrefix_HasNoSpaceInFront() {
			Assert.AreEqual("van der",Dutch.DutchLNamePrefix("Berg, van der"));
			Assert.AreEqual("",Dutch.DutchLNamePrefix("Berg"));
		}

		private static string TryMake(ElectronicClaimFormat electronicClaimFormat,out string error,out int countFiles) {
			string sent="";
			string errorMade="";
			int count=0;
			InFolder(folder => {
				Clearinghouse clearinghouse=MakeReceiver("",x => { x.Eformat=electronicClaimFormat;x.ExportPath=folder+Path.DirectorySeparatorChar; });
				using FormClaimFormItemEdit formClaimFormItemEdit=new FormClaimFormItemEdit();
				sent=Eclaims.MakeFile(clearinghouse,GetQueue("A","T"),BATCH_NUM,EnumClaimMedType.Dental,formClaimFormItemEdit,FormClaimPrint.FillRenaissance,false,new ClaimLaunchReport(),null,out errorMade);
				count=Directory.GetFiles(folder).Length;
			});
			error=errorMade;
			countFiles=count;
			return sent;
		}

		///<summary>READS-RD6, section 18: the texts of the OpenPMS API become the same files, under the same names and byte for byte, as the program's own.</summary>
		[TestMethod]
		public void TheFilesOfTheApi_AreSavedAsTheProgramsOwn() {
			foreach((ElectronicClaimFormat electronicClaimFormat,EclaimsCommBridge eclaimsCommBridge) in new[] { (ElectronicClaimFormat.x837D_5010_dental,EclaimsCommBridge.None),
				(ElectronicClaimFormat.x837D_5010_dental,EclaimsCommBridge.PostnTrack),(ElectronicClaimFormat.Renaissance,EclaimsCommBridge.Renaissance),(ElectronicClaimFormat.Dutch,EclaimsCommBridge.None) })
			{
				string[] arrayClaims={ "Eleven","A" };
				Dictionary<string,byte[]> Make(string[] arrayOfBatch,List<LegacyClaimFile>? listLegacyClaimFiles) {
					Dictionary<string,byte[]> dictFiles=new Dictionary<string,byte[]>();
					InFolder(folder => {
						Clearinghouse clearinghouse=MakeReceiver("RECEIVER1",x => { x.Eformat=electronicClaimFormat;x.CommBridge=eclaimsCommBridge;x.ExportPath=folder+Path.DirectorySeparatorChar;
							x.IsClaimExportAllowed=true; });
						using FormClaimFormItemEdit formClaimFormItemEdit=new FormClaimFormItemEdit();
						Assert.AreNotEqual("",Eclaims.MakeFile(clearinghouse,GetQueue(arrayOfBatch),BATCH_NUM,EnumClaimMedType.Dental,formClaimFormItemEdit,FormClaimPrint.FillRenaissance,true,
							new ClaimLaunchReport(),x => { },out string error,listLegacyClaimFiles),error);
						dictFiles=Directory.GetFiles(folder).OrderBy(x => x,StringComparer.Ordinal).ToDictionary(x => Path.GetFileName(x),File.ReadAllBytes);
					});
					return dictFiles;
				}
				Dictionary<string,byte[]> dictOwn=Make(arrayClaims,null);
				List<LegacyClaimFile> listFiles;
				if(electronicClaimFormat==ElectronicClaimFormat.x837D_5010_dental) {
					listFiles=new List<LegacyClaimFile> { new LegacyClaimFile { ClaimNum=null,Text=x837Controller.GenerateBatch(MakeReceiver("RECEIVER1"),GetQueue(arrayClaims),BATCH_NUM,EnumClaimMedType.Dental) } };
				}
				else {
					listFiles=arrayClaims.SelectMany(x => Make(new[] { x },null).Values.Select(y => new LegacyClaimFile { ClaimNum=Num(x),Text=Encoding.UTF8.GetString(y) })).ToList();
				}
				Assert.IsTrue(LegacyClaimFiles.AreWhole(electronicClaimFormat,listFiles,arrayClaims.Select(Num).ToList()));
				Dictionary<string,byte[]> dictOfApi=Make(arrayClaims,listFiles);
				Assert.AreEqual(electronicClaimFormat==ElectronicClaimFormat.Renaissance ? 3 : electronicClaimFormat==ElectronicClaimFormat.Dutch ? 2 : 1,dictOwn.Count);
				CollectionAssert.AreEqual(dictOwn.Keys,dictOfApi.Keys);
				foreach(string name in dictOwn.Keys) {
					CollectionAssert.AreEqual(WithoutTimes(dictOwn[name]),WithoutTimes(dictOfApi[name]),electronicClaimFormat+" "+eclaimsCommBridge+" "+name);
				}
			}
		}

		///<summary>An X12 batch has the time at which it was made: a day of six or eight digits, then the time (not a number of four before the day).</summary>
		private static byte[] WithoutTimes(byte[] arrayBytes) {
			return Encoding.UTF8.GetBytes(System.Text.RegularExpressions.Regex.Replace(Encoding.UTF8.GetString(arrayBytes),@"(?<=\*)(?:20)?[0-9]{6}\*[0-9]{4,6}(?=\*)","TIME"));
		}

		///<summary>Such a claim made no file, or one with a heading or an empty line, and was marked sent all the same.</summary>
		[TestMethod]
		public void AClaimWithoutItsProcedures_IsRefused_BeforeAnythingIsWritten() {
			long claimProcNum=ClaimProcs.RefreshForClaim(Num("T")).Single().ClaimProcNum;
			foreach(ElectronicClaimFormat electronicClaimFormat in new[] { ElectronicClaimFormat.Renaissance,ElectronicClaimFormat.Dutch }) {
				Assert.AreEqual("Sent",TryMake(electronicClaimFormat,out string error,out int countFiles),error);
				Assert.AreEqual(2,countFiles);
				foreach((string column,object value,string text) in new (string,object,string)[] { ("ClaimNum",0,"have no procedures"),("ProcNum",987654,"has been deleted") }) {
					InCase(new ClaimFileCase("","T") { FuncChanged=() => new[] { ("claimproc",claimProcNum,column,value) } },() => {
						Assert.AreEqual("",TryMake(electronicClaimFormat,out string errorRefused,out int countRefused));
						Assert.AreEqual(0,countRefused,"The other claim of the batch waits too.");
						StringAssert.Contains(errorRefused,text);
						StringAssert.Contains(errorRefused,"Exampleton");//which claim
						Assert.IsFalse(errorRefused.Contains("Sampleton"),errorRefused);
					});
				}
			}
		}

		///<summary>A note with several lines, or a name copied with a tab, stays in its field.</summary>
		[TestMethod]
		public void ALineBreakOrTab_StaysInItsField() {
			InCase(new ClaimFileCase("","Dutch") { FuncChanged=() => new (string,long,string,object)[] {
				("carrier",ClaimFileData.CarrierNumFirst,"CarrierName","Sample\tMutual\r\nDental"),("claim",Num("Dutch"),"ClaimNote","First line\r\nSecond line") } },() => {
				InFolder(folder => {
					Assert.AreEqual("Sent",Dutch.SendBatch(MakeReceiver("",x => x.ExportPath=folder),GetQueue("Dutch"),BATCH_NUM,new ClaimLaunchReport(),out string error),error);
					string[] arrayLines=File.ReadAllLines(Directory.GetFiles(folder).Single());
					Assert.AreEqual(4,arrayLines.Length);
					Assert.AreEqual(1,arrayLines.Skip(1).Select(x => x.Split('\t').Length).Distinct().Count());
					Assert.AreEqual("Sample Mutual Dental",arrayLines[1].Split('\t')[5]);
				});
				InFolder(folder => {
					using FormClaimFormItemEdit formClaimFormItemEdit=new FormClaimFormItemEdit();
					Assert.AreEqual("Sent",Renaissance.SendBatch(MakeReceiver("",x => x.ExportPath=folder+Path.DirectorySeparatorChar),GetQueue("Dutch"),BATCH_NUM,formClaimFormItemEdit,FormClaimPrint.FillRenaissance,
						new ClaimLaunchReport(),out string error),error);
					string[] arrayLines=File.ReadAllLines(Directory.GetFiles(folder).Single());
					Assert.AreEqual(240,arrayLines.Length);
					Assert.AreEqual("230:First line Second line",arrayLines[229]);
				});
			});
		}
		#endregion Faults that were corrected before the files were recorded
	}
}
