// READS-CHART (docs/port-notes/READS-CHART.md, sections 2 and 3): Edit Procedure and Group Note with a scratch database and the stand-in of the API: the window looks the same read from either, a signature that is
// valid in the database is valid in the window, and one call fills it; an answer without a part it needs, a record that is gone and no answer are said. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;
using EditDataRead=OpenPmsDentalBusiness.Api.Procs.ProcedureEditData;

namespace OpenPmsApi.Tests {
	[TestClass]
	public partial class ProcedureWindowTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.FlattenHierarchy;
		private const string SHORT_DATE_OTHER="dd.MM.yyyy";
		private const string POINTS="5,5;6.5,7;20,22;30,31;0,0;40,41";
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static ChartDb _chartDb=null!;
		private static long _procNumSigned;
		private static long _procNumClaimed;
		private static long _procNumGroup;
		private static long _procNumGroupBroken;
		private static long _procNumGroupTwice;
		private static long _procNumGroupOtherDate;

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!B.Prefs.DictIsNull()) {
				B.Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsProcWindows").FullName;
			B.LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			B.Cache.Refresh(B.InvalidType.AllLocal);
			_chartDb=ChartDb.Fill();
			B.Security.CurUser=B.Userods.GetFirstOrDefault(x => !x.IsHidden);
			B.ChartNoteSettings.Save(true);
			AddSigned();
			B.Cache.Refresh(B.InvalidType.AllLocal);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				B.LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			B.Prefs.ClearCache();//the other tests of this assembly have no database
			B.Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
		}

		///<summary>As on a computer that writes dates this way.</summary>
		private static void WithShortDate(string shortDate,Action action) {
			CultureInfo cultureInfoOld=CultureInfo.CurrentCulture;
			CultureInfo cultureInfo=(CultureInfo)cultureInfoOld.Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern=shortDate;
			CultureInfo.CurrentCulture=cultureInfo;
			try {
				action();
			}
			finally {
				CultureInfo.CurrentCulture=cultureInfoOld;
			}
		}

		private static string Sign(string keyData) {
			return B.UI.SigBox.EncryptSigString(System.Security.Cryptography.MD5.HashData(Encoding.UTF8.GetBytes(keyData.Replace("\r\n","\n"))),POINTS);
		}

		private static void AddNote(B.Procedure procedure,Func<B.Procedure,string> funcSign,Func<B.Procedure,string>? funcSign2=null) {
			B.ProcNote procNote=new B.ProcNote { PatNum=procedure.PatNum,ProcNum=procedure.ProcNum,Note=procedure.Note,UserNum=procedure.UserNum,Signature=funcSign(procedure),UserNum2=procedure.UserNum2,
				Signature2=funcSign2==null ? "" : funcSign2(procedure) };
			Crud.ProcNoteCrud.Insert(procNote);
		}

		///<summary>One claim that was sent, and an estimate of the second insurance.</summary>
		private static void AddClaim() {
			List<B.PatPlan> listPatPlans=B.PatPlans.Refresh(_chartDb.Anna.PatNum);
			B.InsSub GetInsSub(int i) => Crud.InsSubCrud.SelectOne(listPatPlans[i].InsSubNum);
			long claimNum=Crud.ClaimCrud.Insert(new B.Claim { PatNum=_chartDb.Anna.PatNum,DateService=ChartDb.DateDone,DateSent=ChartDb.DateDone.AddDays(1),ClaimStatus="S",ClaimType="P",PlanNum=GetInsSub(0).PlanNum,
				InsSubNum=listPatPlans[0].InsSubNum,ProvTreat=_chartDb.Anna.PriProv,ProvBill=_chartDb.Anna.PriProv,ClaimFee=160,InsPayEst=90 });
			Crud.ClaimProcCrud.Insert(new B.ClaimProc { ProcNum=_procNumClaimed,ClaimNum=claimNum,PatNum=_chartDb.Anna.PatNum,ProvNum=_chartDb.Anna.PriProv,Status=B.ClaimProcStatus.NotReceived,PlanNum=GetInsSub(0).PlanNum,
				InsSubNum=listPatPlans[0].InsSubNum,DateCP=ChartDb.DateDone,ProcDate=ChartDb.DateDone,FeeBilled=160,InsPayEst=90,DedApplied=25,Remarks="Sample remark",CopayAmt=-1,AllowedOverride=-1,Percentage=80,
				PercentOverride=-1,NoBillIns=false,PaidOtherIns=-1,BaseEst=108,DedEst=25,DedEstOverride=-1,InsEstTotal=90,InsEstTotalOverride=-1,PaidOtherInsOverride=-1,WriteOffEst=-1,WriteOffEstOverride=-1 });
			Crud.ClaimProcCrud.Insert(new B.ClaimProc { ProcNum=_procNumClaimed,PatNum=_chartDb.Anna.PatNum,ProvNum=_chartDb.Anna.PriProv,Status=B.ClaimProcStatus.Estimate,PlanNum=GetInsSub(1).PlanNum,
				InsSubNum=listPatPlans[1].InsSubNum,DateCP=ChartDb.DateDone,ProcDate=ChartDb.DateDone,FeeBilled=0,CopayAmt=-1,AllowedOverride=-1,Percentage=50,PercentOverride=-1,PaidOtherIns=90,BaseEst=40,
				DedEst=0,DedEstOverride=-1,InsEstTotal=40,InsEstTotalOverride=-1,PaidOtherInsOverride=-1,WriteOffEst=-1,WriteOffEstOverride=-1 });
		}

		///<summary>A procedure and a group note whose signatures are valid, a group note that got another procedure after it was signed, and one with a procedure that is linked twice, its two signatures made
		///over the one order of the links and over the other.</summary>
		private static void AddSigned() {
			long userNum=B.Userods.GetFirstOrDefault(x => !x.IsHidden).UserNum;
			long userNum2=Crud.UserodCrud.Insert(new B.Userod { UserName="Second Signer" });
			B.Procedure procedureDone=B.Procedures.GetOneProc(_chartDb.ProcNumDone,false);
			B.Procedure Make(string procCode,B.ProcStat procStat) {
				B.Procedure procedure=new B.Procedure { PatNum=_chartDb.Anna.PatNum,CodeNum=B.ProcedureCodes.GetCodeNum(procCode),ProcStatus=procStat,ProcDate=ChartDb.DateDone,DateTP=ChartDb.DateDone,
					DateEntryC=ChartDb.DateDone,ProvNum=procedureDone.ProvNum,ProcFee=80,UnitQty=2,UserNum=userNum,Note="Sample note.\r\nIn two lines." };
				procedure.ProcNum=Crud.ProcedureCrud.Insert(procedure);
				return Crud.ProcedureCrud.SelectOne(procedure.ProcNum);
			}
			B.Procedure procedureSigned=Make("D2391",B.ProcStat.C);
			procedureSigned.Note="Sample note.\r\nIn two lines.";
			procedureSigned.UserNum=userNum;
			AddNote(procedureSigned,x => Sign(B.Procedures.GetSignatureKeyData(x)));
			_procNumSigned=procedureSigned.ProcNum;
			_procNumClaimed=Make("D2391",B.ProcStat.C).ProcNum;
			AddClaim();
			long MakeGroup(bool isBrokenAfter,bool isTwice=false) {
				B.Procedure procedureGroup=Make(B.ProcedureCodes.GroupProcCode,B.ProcStat.EC);
				procedureGroup.Note="Sample note of the visit.\r\nSecond line.";
				procedureGroup.UserNum=userNum;
				procedureGroup.UserNum2=userNum2;
				List<long> listProcNums=new List<long> { _chartDb.ProcNumDone,_procNumSigned,_chartDb.ProcNumLocked };
				if(isTwice) {
					listProcNums.Add(_procNumSigned);
				}
				foreach(long procNum in listProcNums) {
					Crud.ProcGroupItemCrud.Insert(new B.ProcGroupItem { GroupNum=procedureGroup.ProcNum,ProcNum=procNum });
				}
				List<B.ProcGroupItem> listProcGroupItems=B.ProcGroupItems.GetForGroup(procedureGroup.ProcNum);
				List<B.ProcGroupItem> listOther=listProcGroupItems.OrderBy(x => x.ProcNum).ThenByDescending(x => x.ProcGroupItemNum).ToList();//the same when nothing is linked twice
				AddNote(procedureGroup,x => Sign(B.GroupNotes.GetSignatureKey(x,listOther)),x => Sign(B.GroupNoteSignatures.GetSignatureKey2(x,listProcGroupItems)));
				if(isBrokenAfter) {
					Crud.ProcGroupItemCrud.Insert(new B.ProcGroupItem { GroupNum=procedureGroup.ProcNum,ProcNum=_chartDb.ProcNumPlan });
				}
				return procedureGroup.ProcNum;
			}
			_procNumGroup=MakeGroup(false);
			_procNumGroupBroken=MakeGroup(true);
			_procNumGroupTwice=MakeGroup(false,isTwice:true);
			WithShortDate(SHORT_DATE_OTHER,() => _procNumGroupOtherDate=MakeGroup(false));
		}
		#endregion The practice

		#region The stand-in
		///<summary>getProcedureEditData and getProcedureGroupNote, made while the program still reads the database.</summary>
		internal sealed class ProcPractice:ScreenPractice {
			private const string PATH="/api/v1/procedurelogs/";
			public readonly Dictionary<string,JsonObject> DictAnswers=new Dictionary<string,JsonObject>();

			public ProcPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
				foreach(long procNum in new[] { _procNumSigned,_procNumClaimed,_chartDb.ProcNumDone,_chartDb.ProcNumPlan }) {
					DictAnswers[PATH+procNum+"/EditData"]=MakeEdit(procNum);
				}
				foreach(long procNum in new[] { _procNumGroup,_procNumGroupBroken,_procNumGroupTwice,_procNumGroupOtherDate }) {
					DictAnswers[PATH+procNum+"/GroupNote"]=MakeGroup(procNum);
				}
			}

			public JsonObject GetEdit(long procNum) => DictAnswers[PATH+procNum+"/EditData"];
			public JsonObject GetGroup(long procNum) => DictAnswers[PATH+procNum+"/GroupNote"];

			protected override bool IsOfScreen(string path) {
				return path.StartsWith(PATH,StringComparison.Ordinal) && (path.EndsWith("/EditData",StringComparison.Ordinal) || path.EndsWith("/GroupNote",StringComparison.Ordinal));
			}

			protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
				return DictAnswers.TryGetValue(path,out JsonObject? jsonObject) ? jsonObject.DeepClone().AsObject() : null;
			}

			private static JsonObject ToJson<T>(T row) where T:B.TableBase => ApiRowValues.ToJson(ApiRowTables.Get<T>(),row);

			private static JsonArray ToRows<T>(IEnumerable<T> listRows) where T:B.TableBase => ToArray(listRows.Select(ToJson));

			private static ProcedureMultiVisit? GetMultiVisit(long procNum) {
				B.ProcMultiVisit? procMultiVisit=B.ProcMultiVisits.GetFirstOrDefault(x => x.ProcNum==procNum);
				return procMultiVisit==null ? null : new ProcedureMultiVisit { GroupProcMultiVisitNum=procMultiVisit.GroupProcMultiVisitNum,IsInProcess=procMultiVisit.IsInProcess };
			}

			internal static JsonObject MakeEdit(long procNum) {
				B.Procedure procedure=B.Procedures.GetOneProc(procNum,false);
				B.Patient patient=B.Patients.GetPat(procedure.PatNum);
				B.ProcEdit.LoadData loadData=B.ProcEdit.GetLoadData(procedure,patient,B.Patients.GetFamily(procedure.PatNum));
				B.ProcNote? procNote=B.ProcNotes.GetNewestForProc(procNum);
				JsonObject jsonObject=ToNode(new OpenPmsDentalBusiness.Api.ProcedureEditData { ProcNum=procNum,PatNum=procedure.PatNum,MultiVisit=GetMultiVisit(procNum),
					Note=procNote==null ? null : new ChartModuleProcNote { ProcNoteNum=procNote.ProcNoteNum,EntryDateTime=procNote.EntryDateTime,UserNum=procNote.UserNum,Note=procNote.Note,IsSigned=procNote.Signature!="",
						IsSigned2=procNote.Signature2!="" },
					PrimaryTeeth=B.ToothInitials.GetPriTeeth(B.ToothInitials.GetPatientData(procedure.PatNum)) });
				JsonObject jsonObjectProcedure=ToJson(procedure);
				jsonObjectProcedure["ETag"]="\"p"+procNum+"\"";
				jsonObjectProcedure["IsLingualClassV"]=B.ProcLingualClassVs.GetForProcs(new List<long> { procNum }).Contains(procNum);
				jsonObject["Procedure"]=jsonObjectProcedure;
				jsonObject["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(procedure.PatNum) };
				jsonObject["PatPlans"]=ToRows(loadData.ListPatPlans);
				jsonObject["InsSubs"]=ToRows(loadData.ListInsSubs);
				jsonObject["InsPlans"]=ToRows(loadData.ListInsPlans);
				jsonObject["Benefits"]=ToRows(loadData.ListBenefits);
				jsonObject["PaySplits"]=ToRows(loadData.ListPaySplitsForProc);
				jsonObject["Payments"]=ToRows(loadData.ListPaymentsForProc);
				jsonObject["Adjustments"]=ToRows(loadData.ArrAdjustments);
				jsonObject["RefAttaches"]=ToRows(loadData.ListRefAttaches);
				jsonObject["ClaimProcs"]=ToRows(loadData.ListClaimProcsForProc);
				jsonObject["Claims"]=ToRows(loadData.ListClaims.Where(x => loadData.ListClaimProcsForProc.Any(y => y.ClaimNum==x.ClaimNum)));
				return jsonObject;
			}

			private static ProcedureNoteSigned? ToSigned(string signature,bool sigIsTopaz) {
				return string.IsNullOrEmpty(signature) ? null : new ProcedureNoteSigned { Signature=signature,SigIsTopaz=sigIsTopaz,IsValid=true };
			}

			internal static JsonObject MakeGroup(long procNum) {
				B.Procedure procedure=B.Procedures.GetOneProc(procNum,false);
				B.ProcNote procNote=B.ProcNotes.GetNewestForProc(procNum)!;
				List<B.ProcGroupItem> listProcGroupItems=B.ProcGroupItems.GetForGroup(procNum);
				JsonObject jsonObject=ToNode(new ProcedureGroupNoteWindow { ProcNum=procNum,PatNum=procedure.PatNum,ProcStatus=procedure.ProcStatus.ToString(),ProcDate=DateOnly.FromDateTime(procedure.ProcDate),
					DateEntryC=DateOnly.FromDateTime(procedure.DateEntryC),ProvNum=procedure.ProvNum,ETag="\"g"+procNum+"\"",IsLocked=procedure.IsLocked,Note=procNote.Note,ProcNoteNum=procNote.ProcNoteNum,
					EntryDateTime=procNote.EntryDateTime,UserNum=procNote.UserNum,UserNum2=procNote.UserNum2,IsSigned=procNote.Signature!="",IsSigned2=procNote.Signature2!="",
					Signed=ToSigned(procNote.Signature,procNote.SigIsTopaz),Signed2=ToSigned(procNote.Signature2,procNote.SigIsTopaz2),ProcNums=listProcGroupItems.Select(x => x.ProcNum).ToList(),
					ProcGroupItemNums=listProcGroupItems.Select(x => x.ProcGroupItemNum).ToList(),
					Procedures=listProcGroupItems.Select(x => x.ProcNum).Distinct().Select(x => B.Procedures.GetOneProc(x,false)).Select(x => new ProcedureGroupNoteWindowProceduresItem { ProcNum=x.ProcNum,CodeNum=x.CodeNum,
						ProcDate=DateOnly.FromDateTime(x.ProcDate),ProcStatus=x.ProcStatus.ToString(),ProvNum=x.ProvNum,ProcFee=(decimal)x.ProcFee,UnitQty=x.UnitQty,BaseUnits=x.BaseUnits,ToothNum=x.ToothNum,
						ToothRange=x.ToothRange,Surf=x.Surf,IsLocked=x.IsLocked,ETag="\"p"+x.ProcNum+"\"",MultiVisit=GetMultiVisit(x.ProcNum),
						IsLingualClassV=B.ProcLingualClassVs.GetForProcs(new List<long> { x.ProcNum }).Contains(x.ProcNum) }).ToList() });
				jsonObject["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(procedure.PatNum) };
				return jsonObject;
			}
		}

		///<summary>One way to read, and the windows opened with it, far off the screen.</summary>
		private sealed class Rig:IDisposable {
			public readonly PatientsKit? Kit;
			public readonly ProcPractice? Practice;
			private readonly ApiEventStream? _apiEventStream;

			public Rig(bool isApi) {
				ScratchDb.Connect(_dbName);
				if(isApi) {
					Kit=new PatientsKit();
					ApiRouting.FuncIsRoutedOverride=x => false;
					Practice=new ProcPractice(Kit.Server);
					_apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
					_apiEventStream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.Now),out _);
					ApiScreenSurroundings.FuncGetStreamOverride=_ => System.Threading.Tasks.Task.FromResult(_apiEventStream);
					PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Procedures;
				}
				B.Security.CurUser=null;//the kit's is not in the database
				B.Cache.Refresh(B.InvalidType.Security);
				B.Security.CurUser=B.Userods.GetFirstOrDefault(x => !x.IsHidden);
			}

			public static void WaitUntil(Func<bool> func,string what) {
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(20);
				while(!func()) {
					Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what);
					Application.DoEvents();
					Thread.Sleep(5);
				}
			}

			public static void Pump(int ms) {
				DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(ms);
				while(DateTime.Now<dateTimeEnd) {
					Application.DoEvents();
					Thread.Sleep(5);
				}
			}

			private static void Show(Form form) {
				form.StartPosition=FormStartPosition.Manual;
				form.Location=new Point(-6000,0);
				form.ShowInTaskbar=false;
				form.Show();
			}

			public FormProcGroup OpenGroup(long procNum,bool isWaited=true) {
				FormProcGroup formProcGroup=new FormProcGroup { FuncDictationHost=() => null! };
				formProcGroup.SetStored(procNum,_chartDb.Anna.PatNum);
				Show(formProcGroup);
				if(isWaited) {
					WaitUntil(() => !formProcGroup.IsReadsWaiting,"the group note");
				}
				Pump(50);
				return formProcGroup;
			}

			public FormProcEdit OpenEdit(long procNum,bool isWaited=true) {
				B.Family family=B.Patients.GetFamily(_chartDb.Anna.PatNum);
				FormProcEdit formProcEdit=new FormProcEdit(FormProcEdit.GetToOpen(procNum,_chartDb.Anna.PatNum)!,family.GetPatient(_chartDb.Anna.PatNum),family);
				Show(formProcEdit);
				if(isWaited) {
					WaitUntil(() => !IsWaiting(formProcEdit),"the procedure");
				}
				Pump(50);
				return formProcEdit;
			}

			public List<string> TakeCalls() {
				List<string> listCalls=Kit!.Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Split('?')[0].Substring("/api/v1".Length)).ToList();
				Kit.Server.ClearRequests();
				return listCalls;
			}

			///<summary>Somebody else changes the procedure, and the event of it comes.</summary>
			public void Happens(FormProcEdit formProcEdit,string type) {
				Practice!.Change();
				ApiEvent apiEvent=new ApiEvent { EventNum=Practice.Num,Type=type,PatNum=_chartDb.Anna.PatNum };
				if(_apiEventStream!.History.Add(apiEvent,out _)) {
					CoveredWindowReads<ProcedureEditQuestion,EditDataRead> coveredWindowReads=Get<CoveredWindowReads<ProcedureEditQuestion,EditDataRead>>(formProcEdit,"_windowReads");
					(coveredWindowReads.Saved as IApiEventFollower)?.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1"));
				}
			}

			public void Dispose() {
				ApiScreenSurroundings.FuncGetStreamOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				_apiEventStream?.Dispose();
				Kit?.Dispose();
			}
		}
		#endregion The stand-in

		#region Looking at a window
		private static T Get<T>(Form form,string name) => (T)form.GetType().GetField(name,FLAGS)!.GetValue(form)!;

		private static bool IsWaiting(FormProcEdit formProcEdit) => (bool)typeof(FormProcEdit).GetProperty("IsReadsWaiting",FLAGS)!.GetValue(formProcEdit)!;

		private static IEnumerable<Control> GetAll(Control control) {
			return control.Controls.Cast<Control>().Where(x => !(x is ScreenNoticePanel) && !(x is SignatureBoxWrapper)).SelectMany(x => new[] { x }.Concat(GetAll(x)));
		}

		///<summary>Every control with what it says and whether it can be used, and the rows of the lists.</summary>
		private static string GetText(Form form) {
			List<string> listLines=new List<string> { form.Text };
			foreach(Control control in GetAll(form).Where(x => x.Name!="")) {
				string text=control is GridOD gridOD ? gridOD.Title+"\n  "+string.Join("\n  ",gridOD.ListGridRows.Select(x => string.Join(" | ",x.Cells.Select(y => y.Text)))) : control.Text;
				bool isReadOnly=control is TextBoxBase textBoxBase && textBoxBase.ReadOnly;
				listLines.Add(control.Name+": "+text+(control.Visible ? "" : " (hidden)")+(control.Enabled ? "" : " (off)")+(isReadOnly ? " (read only)" : ""));
			}
			return string.Join("\n",listLines);
		}

		private static string GetSignature(Form form,string name) {
			SignatureBoxWrapper signatureBoxWrapper=Get<SignatureBoxWrapper>(form,name);
			return (signatureBoxWrapper.IsValid ? "valid" : "invalid")+" "+signatureBoxWrapper.GetNumberOfTabletPoints(false);
		}

		///<summary>What this thread asks the database in the action.</summary>
		private static List<string> GetCommands(Action action) {
			List<string> listCommands=new List<string>();
			QueryMonitor queryMonitor=new QueryMonitor { IsMonitoring=true };
			queryMonitor.Fired+=e => {
				if(e.Tag is DbQueryObj dbQueryObj) {
					lock(listCommands) {
						listCommands.Add(dbQueryObj.Command);
					}
				}
			};
			QueryMonitor.Monitor=queryMonitor;
			try {
				action();
			}
			finally {
				QueryMonitor.Monitor=null;//this thread's own
			}
			return listCommands;
		}
		#endregion Looking at a window

		#region Group Note
		[TestMethod]
		[Timeout(180000)]
		public void AGroupNote_LooksTheSame_FromTheDatabase_AndFromTheApi_AndItsSignaturesAreValid() {
			WindowRig.Run(() => {
				List<string> listTexts=new List<string>();
				foreach(bool isApi in new[] { false,true }) {
					using Rig rig=new Rig(isApi);
					using FormProcGroup formProcGroup=rig.OpenGroup(_procNumGroup);
					Assert.AreEqual("valid 6|valid 6",GetSignature(formProcGroup,"signatureBoxWrapper")+"|"+GetSignature(formProcGroup,"signatureBoxWrapper2"),isApi ? "API" : "database");
					listTexts.Add(GetText(formProcGroup));
				}
				Assert.AreEqual(listTexts[0],listTexts[1]);
				StringAssert.Contains(listTexts[1],"Second line.");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void AGroupNote_WithAProcedureLinkedTwice_HasValidSignatures_OverEitherOrder_BothWays() {
			WindowRig.Run(() => {
				List<string> listTexts=new List<string>();
				foreach(bool isApi in new[] { false,true }) {
					using Rig rig=new Rig(isApi);
					using FormProcGroup formProcGroup=rig.OpenGroup(_procNumGroupTwice);
					Assert.AreEqual("valid 6|valid 6",GetSignature(formProcGroup,"signatureBoxWrapper")+"|"+GetSignature(formProcGroup,"signatureBoxWrapper2"),isApi ? "API" : "database");
					Assert.AreEqual(4,formProcGroup.ListProcedures.Count);
					listTexts.Add(GetText(formProcGroup));
				}
				Assert.AreEqual(listTexts[0],listTexts[1]);
			});
		}

		///<summary>The text that the specification describes for the service, from the answer and the dates of the session that this computer opens.</summary>
		private static string GetTextOfService(JsonObject jsonObject,string nameUserNum) {
			AuthSessionLogFormat authSessionLogFormat=ApiLogFormats.Make(CultureInfo.CurrentCulture);
			DateTimeFormatInfo dateTimeFormatInfo=new DateTimeFormatInfo { ShortDatePattern=authSessionLogFormat.ShortDate!,DateSeparator=authSessionLogFormat.DateSeparator! };
			string ToDay(string name) => (jsonObject[name]==null ? DateOnly.MinValue : DateOnly.ParseExact((string)jsonObject[name]!,"yyyy-MM-dd",CultureInfo.InvariantCulture)).ToString("d",dateTimeFormatInfo);
			return (ToDay("ProcDate")+ToDay("DateEntryC")+((long?)jsonObject[nameUserNum]??0).ToString(CultureInfo.InvariantCulture)+(string)jsonObject["Note"]!
				+string.Concat(jsonObject["ProcGroupItemNums"]!.AsArray().Select(x => ((long)x!).ToString(CultureInfo.InvariantCulture)))).Replace("\r\n","\n");
		}

		///<summary>A day is written as this computer writes it: the program and the service, told so when the session opened, find the same signatures valid and invalid.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ASignature_HoldsWithTheShortDateItWasMadeWith_AndTheServiceAgrees() {
			WindowRig.Run(() => {
				string shortDateHere=CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern;
				foreach((long procNum,string shortDate,bool isValid) in new[] { (_procNumGroupOtherDate,SHORT_DATE_OTHER,true),(_procNumGroupOtherDate,shortDateHere,false),(_procNumGroup,shortDateHere,true),
					(_procNumGroup,SHORT_DATE_OTHER,false) })
				{
					WithShortDate(shortDate,() => {
						List<string> listTexts=new List<string>();
						foreach(bool isApi in new[] { false,true }) {
							string where=(isApi ? "API" : "database")+", "+shortDate;
							using Rig rig=new Rig(isApi);
							using FormProcGroup formProcGroup=rig.OpenGroup(procNum);
							Assert.AreEqual(isValid ? "valid 6|valid 6" : "invalid 0|invalid 0",GetSignature(formProcGroup,"signatureBoxWrapper")+"|"+GetSignature(formProcGroup,"signatureBoxWrapper2"),where);
							listTexts.Add(GetText(formProcGroup));
							if(!isApi) {
								continue;
							}
							JsonObject jsonObject=rig.Practice!.GetGroup(procNum);
							string textOfService=GetTextOfService(jsonObject,"UserNum");
							string textOfService2=GetTextOfService(jsonObject,"UserNum2");
							Assert.AreEqual(textOfService,B.GroupNotes.GetSignatureKey(formProcGroup.ProcedureGroup,formProcGroup.ListProcGroupItems),where);
							Assert.AreEqual(textOfService2,B.GroupNoteSignatures.GetSignatureKey2(formProcGroup.ProcedureGroup,formProcGroup.ListProcGroupItems),where);
							Assert.AreEqual(isValid,Sign(textOfService)==(string)jsonObject["Signed"]!["Signature"]!,where);
							Assert.AreEqual(isValid,Sign(textOfService2)==(string)jsonObject["Signed2"]!["Signature"]!,where);
						}
						Assert.AreEqual(listTexts[0],listTexts[1]);
					});
				}
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void AGroupNote_ThatGotAnotherProcedureSinceItWasSigned_HasInvalidSignatures_BothWays() {
			WindowRig.Run(() => {
				foreach(bool isApi in new[] { false,true }) {
					using Rig rig=new Rig(isApi);
					using FormProcGroup formProcGroup=rig.OpenGroup(_procNumGroupBroken);
					Assert.AreEqual("invalid 0|invalid 0",GetSignature(formProcGroup,"signatureBoxWrapper")+"|"+GetSignature(formProcGroup,"signatureBoxWrapper2"),isApi ? "API" : "database");
				}
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void OpeningAGroupNote_IsOneCall_AndNoQuestionToTheDatabase() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				FormProcGroup? formProcGroup=null;
				List<string> listCommands=GetCommands(() => formProcGroup=rig.OpenGroup(_procNumGroup));
				Assert.AreEqual("",string.Join("\n",listCommands));
				Assert.AreEqual("GET /procedurelogs/"+_procNumGroup+"/GroupNote",string.Join(", ",rig.TakeCalls()));
				Assert.AreEqual(3,formProcGroup!.ListProcedures.Count);
				formProcGroup.Dispose();
			});
		}

		///<summary>Before a signature is made or shown again, the links are read as they are stored then, in the order of its text; one that is gone has none.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheLinksThatASignatureNeeds_AreTheSame_FromTheDatabase_AndFromTheWindowsOwnAnswer() {
			WindowRig.Run(() => {
				string[] arrayTexts=new string[2];
				foreach(bool isApi in new[] { false,true }) {
					using Rig rig=new Rig(isApi);
					using FormProcGroup formProcGroup=rig.OpenGroup(_procNumGroupTwice);
					List<string> listCommands=GetCommands(() => arrayTexts[isApi ? 1 : 0]=string.Join(",",B.ProcGroupItems.GetForGroup(formProcGroup.ProcedureGroup.ProcNum)
						.Select(x => x.ProcGroupItemNum+" "+x.ProcNum))+" "+string.Join(",",B.ProcNoteEditing.GetGroupProcStats(_procNumGroupTwice).Distinct())+" "+B.ProcNoteEditing.GetGroupProcStats(9876543).Count);
					if(isApi) {
						Assert.AreEqual("",string.Join("\n",listCommands));
					}
				}
				Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
				Assert.AreEqual(4,arrayTexts[1].Split(',').Length);
			});
		}

		[TestMethod]
		public void AnAnswerWithoutTheNumbersOfTheLinks_IsRefused_InsteadOfAnInvalidSignature() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				JsonObject jsonObject=rig.Practice!.GetGroup(_procNumGroup).DeepClone().AsObject();
				jsonObject.Remove("ProcGroupItemNums");
				Assert.ThrowsExactly<ApiException>(() => new GroupNoteData(new GroupNoteQuestion(_procNumGroup,1),jsonObject));
				jsonObject=rig.Practice.GetGroup(_procNumGroup).DeepClone().AsObject();
				jsonObject["Signed"]=null;
				Assert.ThrowsExactly<ApiException>(() => new GroupNoteData(new GroupNoteQuestion(_procNumGroup,1),jsonObject));
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void AGroupNoteThatIsGone_IsSaid_AndTheWindowCloses() {
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				using FormProcGroup formProcGroup=rig.OpenGroup(9876543,isWaited:false);
				Rig.WaitUntil(() => formProcGroup.DialogResult==DialogResult.Cancel,"the end of the window");
				Rig.Pump(300);
				Assert.IsTrue(formProcGroup.IsReadsWaiting);//nothing was filled
			});
			StringAssert.Contains(string.Join(" | ",listMessages),"The group note has been deleted.");
		}
		#endregion Group Note

		#region Edit Procedure
		[TestMethod]
		[Timeout(180000)]
		public void AProcedure_LooksTheSame_FromTheDatabase_AndFromTheApi() {
			foreach(long procNum in new[] { _procNumSigned,_procNumClaimed,_chartDb.ProcNumDone }) {
				WindowRig.Run(() => {
					List<string> listTexts=new List<string>();
					foreach(bool isApi in new[] { false,true }) {
						using Rig rig=new Rig(isApi);
						using FormProcEdit formProcEdit=rig.OpenEdit(procNum);
						listTexts.Add(GetText(formProcEdit));
						Assert.AreEqual(procNum!=_procNumClaimed,(bool)typeof(FormProcEdit).GetMethod("IsNoteSignedAtLoad",FLAGS)!.Invoke(formProcEdit,null)!,isApi ? "API" : "database");
						Assert.IsTrue(procNum!=_procNumClaimed || Get<GridOD>(formProcEdit,"gridIns").ListGridRows.Count==2,"The claim's line and the estimate.");
						Assert.IsTrue(Get<SignatureBoxWrapper>(formProcEdit,"signatureBoxWrapper").IsValid || procNum!=_procNumSigned,isApi ? "API" : "database");
					}
					Assert.AreEqual(listTexts[0],listTexts[1]);
				});
			}
		}

		///<summary>The answer has all plans of the family: "(other fam):" stands in the list of estimates as from the database, for a plan whose subscriber is of another family and that covers nobody of this one.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ThePlanOfAnEstimate_IsNamedAsOfAnotherFamily_AsFromTheDatabase() {
			ScratchDb.Connect(_dbName);
			B.PatPlan patPlan=B.PatPlans.Refresh(_chartDb.Anna.PatNum)[0];
			B.InsSub insSub=Crud.InsSubCrud.SelectOne(patPlan.InsSubNum);
			long patNumSubscriber=insSub.Subscriber;
			Assert.AreEqual(-1,B.Patients.GetFamily(_chartDb.Anna.PatNum).GetIndex(_chartDb.Dora.PatNum),"Of another family.");
			insSub.Subscriber=_chartDb.Dora.PatNum;
			Crud.InsSubCrud.Update(insSub);
			List<string> ReadTexts() {
				List<string> listTexts=new List<string>();
				WindowRig.Run(() => {
					foreach(bool isApi in new[] { false,true }) {
						using Rig rig=new Rig(isApi);
						using FormProcEdit formProcEdit=rig.OpenEdit(_procNumClaimed);
						listTexts.Add(string.Join(" | ",Get<GridOD>(formProcEdit,"gridIns").ListGridRows.Select(x => x.Cells[0].Text)));
					}
				});
				return listTexts;
			}
			bool isDropped=false;
			try {
				List<string> listCovered=ReadTexts();
				Assert.AreEqual(listCovered[0],listCovered[1]);
				Assert.IsFalse(listCovered[1].Contains("(other fam):",StringComparison.Ordinal),listCovered[1]);
				Crud.PatPlanCrud.Delete(patPlan.PatPlanNum);
				isDropped=true;
				List<string> listDropped=ReadTexts();
				StringAssert.StartsWith(listDropped[0],"(other fam):");
				Assert.AreEqual(listDropped[0],listDropped[1]);
			}
			finally {
				ScratchDb.Connect(_dbName);
				insSub.Subscriber=patNumSubscriber;
				Crud.InsSubCrud.Update(insSub);
				if(isDropped) {
					Crud.PatPlanCrud.Insert(patPlan,true);
				}
			}
		}

		[TestMethod]
		[Timeout(180000)]
		public void OpeningAProcedure_IsOneCall_AndNoQuestionToTheDatabase() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				B.Family family=B.Patients.GetFamily(_chartDb.Anna.PatNum);
				FormProcEdit formProcEdit=new FormProcEdit(FormProcEdit.GetToOpen(_procNumSigned,_chartDb.Anna.PatNum)!,family.GetPatient(_chartDb.Anna.PatNum),family) { StartPosition=FormStartPosition.Manual,
					Location=new Point(-6000,0),ShowInTaskbar=false };
				List<string> listCommands=GetCommands(() => {
					formProcEdit.Show();
					Rig.WaitUntil(() => !IsWaiting(formProcEdit),"the procedure");
					Rig.Pump(200);
				});
				Assert.AreEqual("",string.Join("\n",listCommands));
				Assert.AreEqual("GET /procedurelogs/"+_procNumSigned+"/EditData",string.Join(", ",rig.TakeCalls()));
				formProcEdit.Dispose();
			});
		}

		///<summary>What the window reads once more while it is open comes from its own answer: the estimates, the laboratory procedures, what was paid. It needs no other right.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhatIsStoredNow_IsTheSame_FromTheDatabase_AndFromTheWindowsOwnAnswer() {
			WindowRig.Run(() => {
				string[] arrayTexts=new string[2];
				foreach(bool isApi in new[] { false,true }) {
					using Rig rig=new Rig(isApi);
					List<string> listLines=new List<string>();
					foreach(long procNum in new[] { _procNumClaimed,_chartDb.ProcNumDone }) {
						using FormProcEdit formProcEdit=rig.OpenEdit(procNum);
						if(isApi) {
							rig.TakeCalls();
						}
						object Call(string method) => typeof(FormProcEdit).GetMethod(method,FLAGS)!.Invoke(formProcEdit,null)!;
						List<string> listCommands=GetCommands(() => listLines.Add(string.Join(",",((List<B.ClaimProc>)Call("ReadClaimProcs")).Select(x => x.ClaimProcNum+" "+x.Status+" "+x.InsPayEst+" "+x.ClaimNum).Order())
							+" labs "+((List<B.Procedure>)Call("ReadLabFees")).Count+" paid "+Call("GetTotalPaid")));
						if(isApi) {
							Assert.AreEqual("",string.Join("\n",listCommands));
							Assert.AreEqual(string.Join(",",Enumerable.Repeat("GET /procedurelogs/"+procNum+"/EditData",3)),string.Join(",",rig.TakeCalls()));
						}
					}
					arrayTexts[isApi ? 1 : 0]=string.Join("\n",listLines);
				}
				Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
				Assert.IsTrue(arrayTexts[1].Split('\n')[0].Split(" labs ")[0].Contains(','),"The claim's line and the estimate: "+arrayTexts[1]);
				Assert.IsFalse(arrayTexts[1].EndsWith(" paid 0",StringComparison.Ordinal),arrayTexts[1]);
			});
		}

		///<summary>With the claims area too, the fee of another code or status comes from the API alone: no fee schedule, discount plan or benefit is read here. Without an answer it stays as it was, and that is said.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AFee_ComesFromTheApi_AndWithoutAnAnswerItStays() {
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				using FormProcEdit formProcEdit=rig.OpenEdit(_chartDb.ProcNumPlan);
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
				bool isAnswering=true;
				List<string> listCodeNums=new List<string>();
				rig.Kit!.Lists.Serve(ApiOperations.LookupFee,call => {
					listCodeNums.Add(call.Query["CodeNum"]);
					return isAnswering ? new JsonObject { ["CodeNum"]=long.Parse(call.Query["CodeNum"]),["Amount"]=123.45,["FeeSched"]=3 } : throw new FakeSetupListsApi.Refusal(403,"permission_required","Not allowed.");
				});
				rig.TakeCalls();
				B.Procedure procedure=Get<B.Procedure>(formProcEdit,"_procedure");
				bool TrySet() => (bool)typeof(FormProcEdit).GetMethod("Reads_TrySetProcFee",FLAGS)!.Invoke(formProcEdit,new object[] { true })!;
				List<string> listCommands=GetCommands(() => {
					Assert.IsTrue(TrySet());
					Assert.IsNull(typeof(FormProcEdit).GetProperty("_listFees",FLAGS)!.GetValue(formProcEdit));
				});
				Assert.AreEqual("",string.Join("\n",listCommands));
				Assert.AreEqual(123.45,procedure.ProcFee);
				Assert.AreEqual(1,rig.TakeCalls().Count);
				Assert.AreEqual(procedure.CodeNum.ToString(),listCodeNums.Single());
				isAnswering=false;
				procedure.ProcFee=50;
				Assert.IsFalse(TrySet());
				Assert.AreEqual(50.0,procedure.ProcFee);
			});
			listMessages.RemoveAll(x => x.Contains("No insurance plan exists for this claim proc."));//said as the window opens: the made-up line of the preauthorization has no plan
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"Not allowed.");
		}

		///<summary>A payment taken elsewhere shows; what is typed stays.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ChangedElsewhere_ThePaymentsAreNew_AndWhatIsTypedStays() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				using FormProcEdit formProcEdit=rig.OpenEdit(_chartDb.ProcNumDone);
				GridOD gridPay=Get<GridOD>(formProcEdit,"gridPay");
				Assert.AreEqual(1,gridPay.ListGridRows.Count);
				Get<Control>(formProcEdit,"textProcFee").Text="99.00";
				JsonArray jsonArray=rig.Practice!.GetEdit(_chartDb.ProcNumDone)["PaySplits"]!.AsArray();
				JsonObject jsonObject=jsonArray[0]!.DeepClone().AsObject();
				jsonObject["SplitNum"]=987654;
				jsonArray.Add(jsonObject);
				rig.Happens(formProcEdit,"paysplit.created");
				Rig.WaitUntil(() => gridPay.ListGridRows.Count==2,"the payment");
				Assert.AreEqual("99.00",Get<Control>(formProcEdit,"textProcFee").Text);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void NoAnswer_IsSaid_NothingCanBeSaved_AndTheProcedureComesLater() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.Practice!.IsDown=true;
				using FormProcEdit formProcEdit=rig.OpenEdit(_procNumSigned,isWaited:false);
				Rig.Pump(1200);
				Assert.IsTrue(IsWaiting(formProcEdit));
				Assert.IsFalse(Get<Control>(formProcEdit,"butSave").Enabled);
				rig.Practice.IsDown=false;
				Rig.WaitUntil(() => !IsWaiting(formProcEdit),"the procedure");
				Rig.Pump(100);
				Assert.IsTrue(Get<Control>(formProcEdit,"butSave").Enabled);
				StringAssert.Contains(Get<Control>(formProcEdit,"textNotes").Text,"In two lines.");
			});
		}

		///<summary>The procedure has come, and the list of providers that its filling needs does not. Without an answer the window closes. Refused, it stays as before, but covered, and no key reaches Save.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(503)]
		[DataRow(403)]
		public void TheFillingStopsHalfWay_ItCountsAsNotFilled_AndClosesWithoutAnAnswer(int status) {
			List<Exception> listSaid=new List<Exception>();
			WindowRig.Run(() => {
				Application.ThreadException+=(sender,e) => listSaid.Add(e.Exception);//of this thread, which ends with the test
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				using Rig rig=new Rig(isApi:true);
				rig.Practice!.HoldReads=holdReads;
				using FormProcEdit formProcEdit=rig.OpenEdit(_procNumSigned,isWaited:false);
				using ListsAway listsAway=new ListsAway(status,B.InvalidType.Providers,nameof(B.Providers));
				holdReads.Set();
				Rig.WaitUntil(() => listSaid.Count>0,"what is said");
				Rig.Pump(300);
				Assert.AreEqual(status==503,formProcEdit.IsDisposed,"Closed.");
				Assert.IsTrue(IsWaiting(formProcEdit),"It counts as not filled.");
				Assert.IsFalse(Get<Control>(formProcEdit,"butSave").Enabled);
				Assert.AreEqual("",string.Join(", ",rig.TakeCalls().Where(x => !x.StartsWith("GET",StringComparison.Ordinal))));
			});
			Assert.AreEqual(status,((ApiException)listSaid[0]).Status);
		}

		///<summary>The list of referrals is not given: without an answer, or refused to this user. The box stayed empty in silence, and Save stored that there is no ordering referral. The window opens as before, says
		///it, and Save keeps the number.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(0)]
		[DataRow(503)]
		[DataRow(403)]
		public void TheOrderingReferral_ThatCannotBeRead_StaysAsItIs(int status) {
			long referralNum=Crud.ReferralCrud.Insert(new B.Referral { LName="Sampleton",FName="Orders" });
			B.Cache.ClearCaches(B.InvalidType.Referral);
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.Practice!.GetEdit(_procNumSigned)["Procedure"]!["OrderingReferralNum"]=referralNum;
				using ListsAway? listsAway=status==0 ? null : new ListsAway(status,B.InvalidType.Referral,nameof(B.Referrals));
				using FormProcEdit formProcEdit=rig.OpenEdit(_procNumSigned);
				StringAssert.Contains(Get<Control>(formProcEdit,"textOrderingProviderOverride").Text,status==0 ? "Sampleton" : "cannot be shown now");
				Assert.AreEqual(referralNum,Get<B.Referral>(formProcEdit,"_referralOrdering").ReferralNum);
				Assert.IsTrue(Get<Control>(formProcEdit,"butSave").Enabled);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void AProcedureThatIsGone_IsSaid_AndTheWindowCloses() {
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				using FormProcEdit formProcEdit=rig.OpenEdit(9876543,isWaited:false);
				Rig.WaitUntil(() => formProcEdit.DialogResult==DialogResult.Cancel,"the end of the window");
				Rig.Pump(300);
			});
			StringAssert.Contains(string.Join(" | ",listMessages),"The procedure has been deleted.");
		}
		#endregion Edit Procedure
	}
}
