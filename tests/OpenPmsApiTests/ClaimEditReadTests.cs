// READS-RD6 (docs/port-notes/READS-RD6.md, part 2): Edit Claim read through the OpenPMS API, with a scratch database and the stand-in of the API: a claim looks the same, read from either; its rows are the same
// column by column; opening is one call and no question to the database; an answer that lacks something is refused; what is typed stays; and what is read again after a save. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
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
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Eclaims;
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimEditData=OpenPmsDentalBusiness.Api.ClaimsArea.ClaimEditData;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Patient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimEditReadTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static ClaimEditDb _claimEditDb=null!;

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsClaimEdit").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			_claimEditDb=ClaimEditDb.Fill();
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			OpenPmsDentalBusiness.Api.PracticeClock.FuncGetPracticeTimeOverride=null;
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ClaimWindowRig.UsePracticeTime();
		}
		#endregion The practice

		#region The rig
		///<summary>Edit Claim far off the screen, with both ways to read.</summary>
		private sealed class ClaimRig:ClaimWindowRig {
			private readonly Dictionary<long,ClaimEditFacts> _dictFacts=new Dictionary<long,ClaimEditFacts>();
			private readonly Patient _patient;
			private readonly Family _family;
			public ClaimEditPractice? Practice;
			public FormClaimEdit Window=null!;

			public ClaimRig(bool isApi):base(_dbName,isApi) {
				_patient=Patients.GetPat(_claimEditDb.Family.Anna.PatNum);
				_family=Patients.GetFamily(_patient.PatNum);
				if(isApi) {
					foreach(long claimNum in new[] { _claimEditDb.ClaimNumSent,_claimEditDb.ClaimNumSecond,_claimEditDb.ClaimNumPreAuth }) {
						_dictFacts[claimNum]=_claimEditDb.GetFacts(claimNum);//while the program still reads the database
					}
					Route(x => Practice=new ClaimEditPractice(x,y => _dictFacts.GetValueOrDefault(y)));
				}
				SignIn();
				if(Practice!=null) {
					Practice.UserNumMe=Security.CurUser.UserNum;
				}
			}

			public ClaimEditFacts FactsOf(long claimNum) => _dictFacts[claimNum];

			public void Remove(long claimNum) => _dictFacts.Remove(claimNum);

			///<summary>Does not wait for the claim.</summary>
			public void Open(long claimNum,int zoom=0,bool isNew=false) {
				Claim claim=IsApi ? new Claim { ClaimNum=claimNum,PatNum=_patient.PatNum } : Claims.GetClaim(claimNum);
				Window=new FormClaimEdit(claim,_patient,_family) { IsNew=isNew };
				Window.GetLayoutManager().ZoomTest=zoom;
				ShowAway(Window);
			}

			public void Show(long claimNum) {
				Open(claimNum);
				WaitShown();
			}

			///<summary>Milliseconds: the constructor, until Show returns (from the database it is filled then), until the claim has come and fills it, and a drawing of it.</summary>
			public double[] Measure(long claimNum) {
				Claim claim=IsApi ? new Claim { ClaimNum=claimNum,PatNum=_patient.PatNum } : Claims.GetClaim(claimNum);
				List<double> listTimes=new List<double>();
				Stopwatch stopwatch=Stopwatch.StartNew();
				void Note() {
					listTimes.Add(stopwatch.Elapsed.TotalMilliseconds);
					stopwatch.Restart();
				}
				Window=new FormClaimEdit(claim,_patient,_family);
				Note();
				ShowAway(Window);
				Note();
				while(IsApi && !WindowRig.Get<bool>(Window,"_isFilled")) {
					Assert.IsTrue(stopwatch.ElapsedMilliseconds<30000,"The window was not filled.");
					Application.DoEvents();
				}
				Application.DoEvents();
				Note();
				Draw().Dispose();
				Note();
				return listTimes.ToArray();
			}

			public void WaitShown() {
				if(IsApi) {
					WaitUntil(() => WindowRig.Get<bool>(Window,"_isFilled"),"the claim");
					WaitUntil(() => Practice!.ListLockCalls.Count>0,"the hold asked for");
				}
				Pump(150);
			}

			///<summary>As after OK to "Changes will be lost.  Continue anyway?", which the window asks whenever it is closed.</summary>
			public void CloseWindow() {
				typeof(FormClaimEdit).GetField("_isClosingWithoutQuestion",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(Window,true);
				Window.Close();
				Assert.IsFalse(Window.Visible);
			}

			public ClaimEditScreen Screen => WindowRig.Get<ClaimEditScreen>(Window,"_claimEditScreen");
		}

		private static string CallOf(long claimNum) => "GET "+ClaimEditPractice.PathOf(claimNum).Substring("/api/v1".Length);

		private static ClaimEditData ReadData(ClaimEditFacts claimEditFacts,ClaimEditParts claimEditParts=ClaimEditParts.None) {
			ClaimEditQuestion claimEditQuestion=new ClaimEditQuestion(claimEditFacts.Claim.ClaimNum,claimEditParts);
			return new ClaimEditData(claimEditQuestion,claimEditFacts.ToAnswer(claimEditParts==ClaimEditParts.None ? "" : claimEditParts.ToString().Replace(" ","",StringComparison.Ordinal)));
		}
		#endregion The rig

		#region Both ways
		///<summary>A sent claim with everything, the one to the second coverage, a preauthorization.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void AClaim_LooksTheSame_FromTheDatabase_AndFromTheApi() {
			WindowRig.Run(() => {
				long[] arrayClaimNums=new[] { _claimEditDb.ClaimNumSent,_claimEditDb.ClaimNumSecond,_claimEditDb.ClaimNumPreAuth };
				List<string>[] arrayTexts=new[] { new List<string>(),new List<string>() };
				List<Bitmap>[] arrayBitmaps=new[] { new List<Bitmap>(),new List<Bitmap>() };
				foreach(bool isApi in new[] { false,true }) {
					foreach(long claimNum in arrayClaimNums) {
						using ClaimRig claimRig=new ClaimRig(isApi);
						claimRig.Show(claimNum);
						claimRig.Draw().Dispose();//the first picture of a process can differ from its own second one
						arrayTexts[isApi ? 1 : 0].Add(claimRig.GetText());
						arrayBitmaps[isApi ? 1 : 0].Add(claimRig.Draw());
					}
				}
				for(int i=0;i<arrayClaimNums.Length;i++) {
					Assert.AreEqual(arrayTexts[0][i],arrayTexts[1][i],"Claim "+i);
					Assert.AreEqual("",ClaimWindowRig.Compare(arrayBitmaps[0][i],arrayBitmaps[1][i]),"Claim "+i);
				}
				//That it is no comparison of nothing
				foreach(string text in new[] { "Fictional Dental","Sample Mutual","D2740","Sample remark","Sample check note","Sample status","Sample tracking note","Sample xray.jpg",_claimEditDb.PatientNote,"NEA-0001" }) {
					StringAssert.Contains(arrayTexts[1][0],text);
				}
				arrayBitmaps.SelectMany(x => x).ToList().ForEach(x => x.Dispose());
			});
		}

		///<summary>How long the window takes to open, in stages: once cold, then the median and the fastest of five openings, or of as many as OPMS_CLAIMEDIT_ROUNDS says. OPMS_CLAIMEDIT_MEASURE: the file for the times; without it
		///nothing is measured. Far off the screen Windows draws nothing by itself, so the drawing is asked for.</summary>
		[TestMethod]
		[Timeout(600000)]
		public void Measure_Opening() {
			string file=Environment.GetEnvironmentVariable("OPMS_CLAIMEDIT_MEASURE")??"";
			if(file=="") {
				return;
			}
			int countRounds=int.TryParse(Environment.GetEnvironmentVariable("OPMS_CLAIMEDIT_ROUNDS"),NumberStyles.None,CultureInfo.InvariantCulture,out int countAsked) ? countAsked : 5;
			string[] arrayStages=new[] { "constructor","shown","filled","drawn" };
			WindowRig.Run(() => {
				foreach(bool isApi in new[] { true,false }) {
					foreach((string name,long claimNum) in new[] { ("claim",_claimEditDb.ClaimNumSent),("preauthorization",_claimEditDb.ClaimNumPreAuth) }) {
						List<double[]> listTimes=new List<double[]>();
						for(int i=0;i<=countRounds;i++) {
							using ClaimRig claimRig=new ClaimRig(isApi);
							listTimes.Add(claimRig.Measure(claimNum));
							claimRig.CloseWindow();
						}
						string ToLine(Func<int,double> func) => string.Join(", ",arrayStages.Select((x,index) => x+" "+func(index).ToString("0",CultureInfo.InvariantCulture)))
							+", all "+Enumerable.Range(0,arrayStages.Length).Sum(func).ToString("0",CultureInfo.InvariantCulture);
						double GetOf(int index,int place) => listTimes.Skip(1).Select(x => x[index]).OrderBy(x => x).ElementAt(place);
						File.AppendAllLines(file,new[] { (isApi ? "API" : "database")+", "+name+", ms","  first: "+ToLine(x => listTimes[0][x]),"  median of "+countRounds+": "+ToLine(x => GetOf(x,countRounds/2)),
							"  fastest of "+countRounds+": "+ToLine(x => GetOf(x,0)) });
					}
				}
			});
		}

		///<summary>The plan of a claim whose subscriber is of another family and that covers the patient no more is another family's; while it covers the patient it is not.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void APlanOfAnotherFamily_IsNamedAsThat_AsFromTheDatabase() {
			ScratchDb.Connect(_dbName);
			Claim claim=Claims.GetClaim(_claimEditDb.ClaimNumSent);
			Assert.AreEqual(-1,Patients.GetFamily(claim.PatNum).GetIndex(InsSubs.GetOne(claim.InsSubNum).Subscriber),"Of another family.");
			PatPlan patPlan=PatPlans.Refresh(claim.PatNum).Single(x => x.InsSubNum==claim.InsSubNum);
			List<string> ReadTexts() {
				List<string> listTexts=new List<string>();
				WindowRig.Run(() => {
					foreach(bool isApi in new[] { false,true }) {
						using ClaimRig claimRig=new ClaimRig(isApi);
						claimRig.Show(claim.ClaimNum);
						listTexts.Add(WindowRig.Get<Control>(claimRig.Window,"textPlan").Text+" | "+WindowRig.Get<Control>(claimRig.Window,"textPlan2").Text);
					}
				});
				return listTexts;
			}
			List<string> listCovered=ReadTexts();
			Assert.AreEqual(listCovered[0],listCovered[1]);
			Assert.IsFalse(listCovered[1].Contains("(other fam):",StringComparison.Ordinal),listCovered[1]);
			DataCore.NonQ("DELETE FROM patplan WHERE PatPlanNum="+POut.Long(patPlan.PatPlanNum));
			try {
				List<string> listDropped=ReadTexts();
				Assert.AreEqual("(other fam):"+listCovered[0],listDropped[0]);
				Assert.AreEqual(listDropped[0],listDropped[1]);
			}
			finally {
				ScratchDb.Connect(_dbName);
				OpenPmsDentalBusiness.Crud.PatPlanCrud.Insert(patPlan,true);
			}
		}

		///<summary>A row of the claim whose procedure was deleted: the API's answer has the procedure. The window shows the row without a tooth and with a procedure fee of 0 either way.
		///In Canada a click on it, which looks for its labs, closed the program with an error.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void ARowOfADeletedProcedure_LooksTheSame_AndCanBeClicked() {
			ScratchDb.Connect(_dbName);
			ClaimProc claimProc=ClaimProcs.RefreshForClaim(_claimEditDb.ClaimNumSent).Single(x => x.CodeSent=="D2740");
			DataCore.NonQ("UPDATE procedurelog SET ProcStatus="+(int)ProcStat.D+" WHERE ProcNum="+POut.Long(claimProc.ProcNum));
			try {
				ClaimEditData claimEditData=ReadData(_claimEditDb.GetFacts(_claimEditDb.ClaimNumSent));
				Assert.IsFalse(claimEditData.LoadData.ListProcs.Any(x => x.ProcNum==claimProc.ProcNum));
				Assert.AreEqual(claimProc.ProcNum,claimEditData.ListProcsDeleted.Single().ProcNum);
				WindowRig.Run(() => {
					string[] arrayTexts=new string[2];
					foreach(bool isApi in new[] { false,true }) {
						using ClaimRig claimRig=new ClaimRig(isApi);
						claimRig.Show(_claimEditDb.ClaimNumSent);
						arrayTexts[isApi ? 1 : 0]=claimRig.GetText();
						GridOD gridProc=WindowRig.Get<GridOD>(claimRig.Window,"gridProc");
						int index=gridProc.ListGridRows.FindIndex(x => ((ClaimProc)x.Tag).ClaimProcNum==claimProc.ClaimProcNum);
						Assert.IsTrue(index>=0,"The row is still there.");
						gridProc.SetSelected(index,true);
						CultureInfo cultureInfo=CultureInfo.CurrentCulture;
						try {
							CultureInfo.CurrentCulture=new CultureInfo("en-CA");
							WindowRig.Call(claimRig.Window,"SelectLabProcs");
						}
						finally {
							CultureInfo.CurrentCulture=cultureInfo;
						}
						CollectionAssert.AreEqual(new[] { index },gridProc.SelectedIndices);
					}
					Assert.AreEqual(arrayTexts[0],arrayTexts[1]);
				});
			}
			finally {
				ScratchDb.Connect(_dbName);
				DataCore.NonQ("UPDATE procedurelog SET ProcStatus="+(int)ProcStat.C+" WHERE ProcNum="+POut.Long(claimProc.ProcNum));
			}
		}

		///<summary>The blue book's rows of the claim: the API's saves keep them, so the window that is closed writes them only when it read the claim from the database.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheBlueBook_IsWrittenByTheWindow_OnlyFromTheDatabase() {
			WindowRig.Run(() => {
				foreach(bool isApi in new[] { false,true }) {
					using ClaimRig claimRig=new ClaimRig(isApi);
					claimRig.Show(_claimEditDb.ClaimNumSent);
					List<string> listCommands=ClaimWindowRig.Listen(claimRig.CloseWindow);
					Assert.AreEqual(!isApi,listCommands.Any(x => x.Contains("insbluebook",StringComparison.OrdinalIgnoreCase)),string.Join("\n",listCommands));
				}
			});
		}

		///<summary>What a batch through the connection to the OpenPMS API is warned about: the kinds of the attachments, the payer and the codes come from the same read.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhatABatchIsWarnedAbout_IsTheSame() {
			static string ToText(IEnumerable<OpenPmsApiAttachmentRequirements.ClaimToCheck> listClaimsToCheck) => string.Join("\n",listClaimsToCheck.OrderBy(x => x.ClaimNum).Select(x =>
				x.ClaimNum+" "+x.CarrierNum+" "+x.ElectId+" "+x.IsAttachmentsByMail+" "+string.Join(",",x.ListProcCodes.OrderBy(y => y))+" "+string.Join(",",x.HashSetTypesOnClaim.OrderBy(y => y))));
			ScratchDb.Connect(_dbName);
			List<long> listClaimNums=new List<long> { _claimEditDb.ClaimNumSent,_claimEditDb.ClaimNumSecond,_claimEditDb.ClaimNumPreAuth };
			ClaimAttachKinds.Upsert("xray.jpg",ImageType.Radiograph);
			DataCore.NonQ("UPDATE claim SET Radiographs=0 WHERE ClaimNum="+POut.Long(_claimEditDb.ClaimNumSent));//so that only the image says it
			try {
				string expected=ToText(OpenPmsApiAttachmentRequirements.GetClaimsToCheck(Claims.GetClaimsFromClaimNums(listClaimNums)));
				StringAssert.Contains(expected,"RB");
				StringAssert.Contains(expected,"D2391,D2740");
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				ClaimEditFacts claimEditFacts=claimRig.FactsOf(_claimEditDb.ClaimNumSent);
				claimEditFacts.Attachments=claimEditFacts.Attachments.Select(x => (x.claimAttach,x.claimAttach.ActualFileName=="xray.jpg" ? "Radiograph" : (string?)null)).ToList();
				Assert.AreEqual(expected,ToText(OpenPmsApiAttachmentRequirements.ReadClaimsToCheck(listClaimNums.Append(999999).ToList())),"One that is gone is left out.");
				claimRig.Practice!.IsDown=true;
				Assert.AreEqual(0,OpenPmsApiAttachmentRequirements.ReadClaimsToCheck(listClaimNums).Count,"No warning, and no refusal.");
			}
			finally {
				ScratchDb.Connect(_dbName);
				DataCore.NonQ("DELETE FROM claimattachkind");
				DataCore.NonQ("UPDATE claim SET Radiographs=2 WHERE ClaimNum="+POut.Long(_claimEditDb.ClaimNumSent));
			}
		}

		///<summary>By every public field of the program's row but those that the API has no column for: what the save sends is made from these rows.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void EveryRow_IsTheSame_ColumnByColumn() {
			ScratchDb.Connect(_dbName);
			Patient patient=Patients.GetPat(_claimEditDb.Family.Anna.PatNum);
			int count=0;
			void Check<T>(IEnumerable<T> rows,IEnumerable<T> rowsApi) where T:TableBase {
				T[] array=rows.Where(x => x!=null).ToArray();
				T[] arrayApi=rowsApi.Where(x => x!=null).ToArray();
				Assert.AreEqual(array.Length,arrayApi.Length,typeof(T).Name);
				foreach(FieldInfo fieldInfo in typeof(T).GetFields(BindingFlags.Instance|BindingFlags.Public).Where(x => x.Name!="Attachments" && !ApiRowTables.Get<T>().NotServed.ContainsKey(x.Name))) {
					for(int i=0;i<array.Length;i++) {
						object? value=fieldInfo.GetValue(array[i]);
						object? valueApi=fieldInfo.GetValue(arrayApi[i]);
						Assert.AreEqual(value is OpenPmsDentalBusiness.Interval ? value.ToString() : value,valueApi is OpenPmsDentalBusiness.Interval ? valueApi.ToString() : valueApi,typeof(T).Name+"."+fieldInfo.Name);
						count++;
					}
				}
			}
			foreach(long claimNum in new[] { _claimEditDb.ClaimNumSent,_claimEditDb.ClaimNumSecond,_claimEditDb.ClaimNumPreAuth }) {
				Claim claim=Claims.GetClaim(claimNum);
				ClaimEdit.LoadData loadData=ClaimEdit.GetLoadData(patient,Patients.GetFamily(patient.PatNum),claim);
				ClaimEditData claimEditData=ReadData(_claimEditDb.GetFacts(claimNum));
				ClaimEdit.LoadData loadDataApi=claimEditData.LoadData;
				Check(new[] { claim },new[] { claimEditData.Claim });
				Assert.AreEqual(claim.AttachedImages,claimEditData.Claim.AttachedImages);
				Assert.AreEqual(claim.AttachedModels,claimEditData.Claim.AttachedModels);
				Check(claim.Attachments,claimEditData.Claim.Attachments);
				Check(loadData.ListPatPlans,loadDataApi.ListPatPlans);
				Check(loadDataApi.ListInsSubs.Select(x => loadData.ListInsSubs.Find(y => y.InsSubNum==x.InsSubNum)!),loadDataApi.ListInsSubs);
				Check(loadDataApi.ListInsPlans.Select(x => loadData.ListInsPlans.Find(y => y.PlanNum==x.PlanNum)!),loadDataApi.ListInsPlans);
				Check(loadData.ListClaimProcs.Where(x => x.ClaimNum==claimNum),loadDataApi.ListClaimProcs.Where(x => x.ClaimNum==claimNum));
				List<long> listProcNums=claimEditData.LoadData.ListProcs.Select(x => x.ProcNum).ToList();
				Check(loadData.ListClaimProcs.Where(x => x.ClaimNum!=claimNum && listProcNums.Contains(x.ProcNum)).OrderBy(x => x.ClaimProcNum),loadDataApi.ListClaimProcs.Where(x => x.ClaimNum!=claimNum).OrderBy(x => x.ClaimProcNum));
				Check(loadData.ListProcs.Where(x => listProcNums.Contains(x.ProcNum)),loadDataApi.ListProcs);
				Check(loadData.ListClaimValCodes,loadDataApi.ListClaimValCodes);
				Check(new[] { loadData.ClaimCondCodeLogCur },new[] { loadDataApi.ClaimCondCodeLogCur });
				Check(loadData.ListCustomStatusEntries,loadDataApi.ListCustomStatusEntries);
				Assert.AreEqual(loadData.TablePayments.Rows.Count,loadDataApi.TablePayments.Rows.Count);
				for(int i=0;i<loadData.TablePayments.Rows.Count;i++) {
					foreach(DataColumn dataColumn in loadData.TablePayments.Columns) {
						Assert.AreEqual(loadData.TablePayments.Rows[i][dataColumn].ToString(),loadDataApi.TablePayments.Rows[i][dataColumn.ColumnName].ToString(),dataColumn.ColumnName);
					}
				}
				CollectionAssert.AreEqual(ToothInitials.GetMissingOrHiddenTeeth(loadData.ListToothInitials),loadDataApi.ListMissingTeeth);
				CollectionAssert.AreEqual(ClaimPayments.GetClaimPaymentsWithEobAttach(loadData.ListClaimProcs.Where(x => x.ClaimNum==claimNum && x.ClaimPaymentNum!=0).Select(x => x.ClaimPaymentNum).ToList())
					.Select(x => x.ClaimPaymentNum).OrderBy(x => x).ToList(),claimEditData.ListClaimPaymentNumsWithEob.OrderBy(x => x).ToList());
			}
			Assert.IsTrue(count>700,"Compared: "+count);
		}

		///<summary>What the clinic's own row of the clearinghouse says about attachments comes with the claim: the list of clearinghouses is not asked for, which the window waited for at each opening.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheClinicsClearinghouse_ComesWithTheClaim() {
			ScratchDb.Connect(_dbName);
			Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,false);
			Cache.Refresh(InvalidType.Prefs);
			try {
				WindowRig.Run(() => {
					foreach(bool isAllowed in new[] { false,true }) {
						using ClaimRig claimRig=new ClaimRig(isApi:true);
						ClaimEditFacts claimEditFacts=claimRig.FactsOf(_claimEditDb.ClaimNumSent);
						claimEditFacts.Claim.ClinicNum=1;
						claimEditFacts.IsAttachmentSendAllowed=isAllowed;
						claimRig.TakeCalls();
						claimRig.Show(_claimEditDb.ClaimNumSent);
						Clearinghouse clearinghouse=WindowRig.Get<Clearinghouse>(claimRig.Window,"_clearinghouse");
						Assert.AreEqual((claimEditFacts.HqClearinghouseNum,isAllowed),((long?)clearinghouse.ClearinghouseNum,clearinghouse.IsAttachmentSendAllowed));
						Assert.IsFalse(claimRig.TakeCalls().Any(x => x.Contains("learinghouse",StringComparison.Ordinal)));
						Assert.AreNotSame(Clearinghouses.GetClearinghouse(clearinghouse.ClearinghouseNum),clearinghouse,"Not the list's own row.");
					}
				});
			}
			finally {
				ScratchDb.Connect(_dbName);
				Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,true);
				Cache.Refresh(InvalidType.Prefs);
			}
		}

		///<summary>Until the claim is there everything is grey, from before the window opens. Then each control is where it is and as it is when the window is filled from the database.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void Everything_IsGreyUntilTheClaimIsThere_AndThenAsFromTheDatabase() {
			WindowRig.Run(() => {
				static IEnumerable<Control> Of(Control control) => control.Controls.Cast<Control>().Where(x => !(x is ScreenNoticePanel));
				static List<string> List(Control control,string path) => Of(control).SelectMany(x => List(x,path+"/"+x.Name)
					.Prepend(path+"/"+x.Name+" "+x.Bounds+" "+x.Font.Size.ToString(CultureInfo.InvariantCulture)+" "+x.Font.Style+" "+x.Visible+" "+x.Enabled+" "+x.Anchor+" "+x.Dock)).ToList();
				foreach(int zoom in new[] { 100,125 }) {
					List<string>[] arrayLines=new List<string>[2];
					foreach(bool isApi in new[] { false,true }) {
						using ClaimRig claimRig=new ClaimRig(isApi);
						claimRig.Open(_claimEditDb.ClaimNumSent,zoom);
						Assert.AreEqual(!isApi,Of(claimRig.Window.PanelClient).Any(x => x.Enabled));
						claimRig.WaitShown();
						arrayLines[isApi ? 1 : 0]=List(claimRig.Window,"");
						arrayLines[isApi ? 1 : 0].Sort(StringComparer.Ordinal);
					}
					Assert.IsTrue(arrayLines[0].Count>200,"Controls: "+arrayLines[0].Count);
					CollectionAssert.AreEqual(arrayLines[0],arrayLines[1],"Zoom "+zoom+": "+string.Join(" | ",arrayLines[0].Except(arrayLines[1]).Take(3))+" => "+string.Join(" | ",arrayLines[1].Except(arrayLines[0]).Take(3)));
				}
			});
		}

		///<summary>The point of the whole piece: one call, and the window asks the database nothing.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Opening_IsOneCall_AndNoQuestionToTheDatabase() {
			WindowRig.Run(() => {
				using(ClaimRig claimRigFirst=new ClaimRig(isApi:true)) {
					claimRigFirst.Show(_claimEditDb.ClaimNumSecond);//what is read once per start is read
				}
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				claimRig.TakeCalls();
				List<string> listCommands=ClaimWindowRig.Listen(() => claimRig.Show(_claimEditDb.ClaimNumSent));
				Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
				CollectionAssert.AreEqual(new[] { CallOf(_claimEditDb.ClaimNumSent),"POST /claims/"+_claimEditDb.ClaimNumSent+"/TakeEditLock" },claimRig.TakeCalls());
			});
		}

		///<summary>The identifier that the practice's prefix gives comes with the claim. One that this user may not see is neither shown nor made here: the save sends an empty one, which the service fills in.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ThePreparedIdentifier_ComesWithTheClaim_AndAWithheldOneIsNotShown() {
			WindowRig.Run(() => {
				foreach((string prepared,string own,string expected) in new[] { ("EX-77","","EX-77|EX-77"),("EX-77","OWN-1","EX-77|OWN-1"),("","","|"),("","OWN-1","|OWN-1") }) {
					using ClaimRig claimRig=new ClaimRig(isApi:true);
					ClaimEditFacts claimEditFacts=claimRig.FactsOf(_claimEditDb.ClaimNumSent);
					claimEditFacts.ClaimIdentifierPrepared=prepared;
					claimEditFacts.Claim.ClaimIdentifier=own;
					claimRig.Show(_claimEditDb.ClaimNumSent);
					Assert.AreEqual(expected,WindowRig.Get<Control>(claimRig.Window,"textClaimIdOriginal").Text+"|"+WindowRig.Get<Control>(claimRig.Window,"textClaimIdentifier").Text);
				}
			});
		}
		#endregion Both ways

		#region One person at a time
		private static Control GetLock(ClaimRig claimRig,string name) => WindowRig.Get<Control>(claimRig.Window,name);

		private static bool IsHeld(ClaimRig claimRig) => WindowRig.Get<bool>(claimRig.Window,"_isLockHeld");

		[TestMethod]
		[Timeout(180000)]
		public void TheClaimIsTakenWhenItOpens_AndGivenBackWhenItCloses() {
			WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				claimRig.Show(_claimEditDb.ClaimNumSent);
				claimRig.WaitUntil(() => IsHeld(claimRig),"the claim taken");
				WindowRig.Call(claimRig.Window,"Lock_TimerTick");
				claimRig.WaitUntil(() => claimRig.Practice!.ListLockCalls.Count==2,"kept");
				claimRig.CloseWindow();
				string computer=" "+ODEnvironment.MachineName;
				CollectionAssert.AreEqual(new[] { "Take"+computer,"Keep"+computer,"GiveBack"+computer },claimRig.Practice!.ListLockCalls);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void SomebodyHasTheClaim_ItIsShownOnly_UntilItIsFree_AndIsNeverTakenByItself() {
			WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				claimRig.Practice!.Holder=new ClaimEditPractice.ClaimLockHolder { LockNum=7,UserNum=claimRig.Practice.UserNumMe,ComputerName="FRONT-2" };//also oneself, at another computer
				claimRig.Show(_claimEditDb.ClaimNumSent);
				claimRig.WaitUntil(() => WindowRig.Get<bool>(claimRig.Window,"_isLockReadOnly"),"shown only");
				StringAssert.StartsWith(GetLock(claimRig,"_labelLockBand").Text,"Being edited by "+Security.CurUser.UserName+" on FRONT-2 since ");
				Assert.IsFalse(GetLock(claimRig,"butSave").Enabled);
				Assert.IsFalse(GetLock(claimRig,"_butLockEditNow").Visible);
				claimRig.WaitUntil(() => claimRig.TakeCalls().Exists(x => x.StartsWith("GET ",StringComparison.Ordinal) && x.EndsWith("/EditLock",StringComparison.Ordinal)),"the waiting one's question");
				claimRig.Pump(100);
				claimRig.Practice.Holder=null;
				claimRig.Practice.Change();
				WindowRig.Call(claimRig.Window,"Lock_TimerTick");
				claimRig.WaitUntil(() => GetLock(claimRig,"_labelLockBand").Text==Security.CurUser.UserName+" closed the claim.","free");
				Assert.IsTrue(GetLock(claimRig,"_butLockEditNow").Visible);
				Assert.IsNull(claimRig.Practice.Holder);
				claimRig.Window.Close();
				CollectionAssert.AreEqual(new[] { "Take "+ODEnvironment.MachineName },claimRig.Practice.ListLockCalls,"What it does not have it does not give back.");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheHoldIsLost_WhatIsTypedStaysOnTheScreen_AndCannotBeSaved() {
			WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				claimRig.Show(_claimEditDb.ClaimNumSent);
				claimRig.WaitUntil(() => IsHeld(claimRig),"the claim taken");
				GetLock(claimRig,"textNote").Text="Typed here";
				claimRig.Practice!.Holder=null;
				WindowRig.Call(claimRig.Window,"Lock_TimerTick");
				claimRig.WaitUntil(() => WindowRig.Get<bool>(claimRig.Window,"_isLockReadOnly"),"shown only");
				Assert.AreEqual(ClaimEditLocks.TEXT_LOST,GetLock(claimRig,"_labelLockBand").Text);
				Assert.AreEqual("Typed here",GetLock(claimRig,"textNote").Text);
				Assert.IsFalse(GetLock(claimRig,"butSave").Enabled);
			});
		}

		///<summary>The hold guards the window and no save: without an answer the claim can be edited as before.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void NoAnswerAboutTheHold_TheClaimIsEditedWithoutOne() {
			List<string> listMessages=WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				claimRig.Practice!.IsLockDown=true;
				claimRig.Show(_claimEditDb.ClaimNumSent);
				claimRig.Pump(1500);
				Assert.IsTrue(GetLock(claimRig,"butSave").Enabled);
				Assert.IsFalse(IsHeld(claimRig));
				claimRig.CloseWindow();
				Assert.IsFalse(claimRig.Practice.ListLockCalls.Exists(x => x.StartsWith("GiveBack",StringComparison.Ordinal)));
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		private static void AssertShownOnly(ClaimRig claimRig,long claimNum) {
			claimRig.Open(claimNum);
			claimRig.WaitUntil(() => WindowRig.Get<bool>(claimRig.Window,"_isFilled"),"the claim");
			claimRig.Pump(500);
			Assert.IsFalse(GetLock(claimRig,"butSave").Enabled);
			Assert.IsNull(typeof(FormClaimEdit).GetField("_panelLockBand",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(claimRig.Window),"Nobody has the claim.");
		}

		///<summary>A window that only shows the claim holds up nobody else.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WithoutTheRight_TheClaimIsNotTaken() {
			ScratchDb.Connect(_dbName);
			string where=" WHERE PermType="+POut.Enum(EnumPermType.ClaimSentEdit);
			DataCore.NonQ("UPDATE grouppermission SET NewerDate='2999-01-01'"+where);//only claims that are sent after that day
			try {
				WindowRig.Run(() => {
					using ClaimRig claimRig=new ClaimRig(isApi:true);
					AssertShownOnly(claimRig,_claimEditDb.ClaimNumSent);
					Assert.IsTrue(WindowRig.Get<bool>(claimRig.Window,"_isNotAuthorized"));
					claimRig.CloseWindow();
					Assert.AreEqual(0,claimRig.Practice!.ListLockCalls.Count,string.Join(" | ",claimRig.Practice.ListLockCalls));
				});
			}
			finally {
				DataCore.NonQ("UPDATE grouppermission SET NewerDate='0001-01-01'"+where);
				Cache.Refresh(InvalidType.Security);
			}
		}

		[TestMethod]
		[Timeout(180000)]
		[DataRow(false)]
		[DataRow(true)]
		public void AClaimOfAHiddenOrAnotherClinic_IsNotTaken(bool isHidden) {
			ScratchDb.Connect(_dbName);
			long clinicNum=OpenPmsDentalBusiness.Crud.ClinicCrud.Insert(new OpenPmsDentalBusiness.Clinic { Abbr="West",Description="West",IsHidden=isHidden });
			long clinicNumOwn=OpenPmsDentalBusiness.Crud.ClinicCrud.Insert(new OpenPmsDentalBusiness.Clinic { Abbr="East",Description="East" });
			Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,false);
			Cache.Refresh(InvalidType.Prefs,InvalidType.Providers);
			try {
				WindowRig.Run(() => {
					using ClaimRig claimRig=new ClaimRig(isApi:true);
					if(!isHidden) {
						OpenPmsDentalBusiness.Userod userod=Security.CurUser.Copy();
						userod.ClinicIsRestricted=true;
						userod.ClinicNum=clinicNumOwn;
						Security.CurUser=userod;
						Assert.IsFalse(Clinics.GetForUserod(userod).Exists(x => x.ClinicNum==clinicNum));
					}
					claimRig.FactsOf(_claimEditDb.ClaimNumSent).Claim.ClinicNum=clinicNum;
					AssertShownOnly(claimRig,_claimEditDb.ClaimNumSent);
					Assert.IsTrue(WindowRig.Get<bool>(claimRig.Window,"_isClinicHidden"));
					claimRig.CloseWindow();
					Assert.AreEqual(0,claimRig.Practice!.ListLockCalls.Count,string.Join(" | ",claimRig.Practice.ListLockCalls));
				});
			}
			finally {
				Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,true);
				DataCore.NonQ("DELETE FROM clinic WHERE ClinicNum IN("+POut.Long(clinicNum)+","+POut.Long(clinicNumOwn)+")");
				Cache.Refresh(InvalidType.Prefs,InvalidType.Providers);
			}
		}

		///<summary>The API knows it better than the window did: the claim is shown only, and nothing is said.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheHoldIsRefused_TheClaimIsShownOnly_WithoutAMessage() {
			List<string> listMessages=WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				claimRig.Practice!.IsLockRefused=true;
				claimRig.Show(_claimEditDb.ClaimNumSent);
				claimRig.WaitUntil(() => WindowRig.Get<bool>(claimRig.Window,"_isLockReadOnly"),"shown only");
				Assert.IsFalse(GetLock(claimRig,"butSave").Enabled);
				Assert.IsTrue(GetLock(claimRig,"butPrint").Enabled);
				Assert.IsNull(typeof(FormClaimEdit).GetField("_panelLockBand",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(claimRig.Window),"Nobody has the claim.");
				claimRig.CloseWindow();
				CollectionAssert.AreEqual(new[] { "Take "+ODEnvironment.MachineName },claimRig.Practice.ListLockCalls);
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheHoldIsRefusedOnEditNow_TheClaimStaysShownOnly_WithoutAMessage() {
			List<string> listMessages=WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				claimRig.Practice!.Holder=new ClaimEditPractice.ClaimLockHolder { LockNum=7,UserNum=claimRig.Practice.UserNumMe,ComputerName="FRONT-2" };
				claimRig.Show(_claimEditDb.ClaimNumSent);
				claimRig.WaitUntil(() => WindowRig.Get<bool>(claimRig.Window,"_isLockReadOnly"),"shown only");
				claimRig.Practice.Holder=null;
				WindowRig.Call(claimRig.Window,"Lock_TimerTick");
				claimRig.WaitUntil(() => GetLock(claimRig,"_butLockEditNow").Visible,"free");
				claimRig.Practice.IsLockRefused=true;
				typeof(FormClaimEdit).GetMethod("butLockEditNow_Click",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(claimRig.Window,new object?[] { null,EventArgs.Empty });
				Assert.IsFalse(GetLock(claimRig,"_butLockEditNow").Visible);
				Assert.IsTrue(claimRig.Window.Visible);
				Assert.IsFalse(GetLock(claimRig,"butSave").Enabled);
				claimRig.CloseWindow();
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		[TestMethod]
		[Timeout(180000)]
		public void ClosedBeforeTheAnswer_TheClaimIsGivenBack() {
			WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				using ManualResetEventSlim holdTake=new ManualResetEventSlim();
				claimRig.Practice!.HoldTake=holdTake;
				claimRig.Show(_claimEditDb.ClaimNumSent);
				claimRig.CloseWindow();
				holdTake.Set();
				claimRig.WaitUntil(() => claimRig.Practice.ListLockCalls.Count==2,"given back");
				claimRig.WaitUntil(() => claimRig.Practice.Holder==null,"free");
				Assert.IsFalse(ClaimEditLockCalls.Release(_claimEditDb.ClaimNumSent),"Nobody has it.");
				claimRig.Practice.Holder=new ClaimEditPractice.ClaimLockHolder { LockNum=8,UserNum=5,ComputerName="FRONT-2" };
				Assert.IsTrue(ClaimEditLockCalls.Release(_claimEditDb.ClaimNumSent));
			});
		}
		#endregion One person at a time

		#region An answer that lacks something
		///<summary>AttachedImages and AttachedModels: numbers of a paper form of 2006 that the save takes. Shown as 0 for want of an answer, they would be stored as 0.</summary>
		[TestMethod]
		public void AFieldIsMissing_TheAnswerIsRefused_NothingIsShownAsZeroOrEmpty() {
			ScratchDb.Connect(_dbName);
			ClaimEditFacts claimEditFacts=_claimEditDb.GetFacts(_claimEditDb.ClaimNumSent);
			ReadData(claimEditFacts,ClaimEditParts.PaymentEntry|ClaimEditParts.OrthoBanding);
			foreach(string part in new[] { "Claim","Claim.AttachedImages","Claim.AttachedModels","Claim.ETag","PatNum","Attachments","ClaimProcs","OtherClaimProcs","Procedures","PatPlans","InsSubs","InsPlans","People","Payments","Trackings",
				"ValueCodes","ConditionCodes","MissingTeeth","ExtractedTeeth","Sending","EraEtransNums","HasPreAuthEob","IsPlanGone","PaymentEntry","OrthoBanding" })
			{
				claimEditFacts.PartMissing=part;
				ApiException apiException=Assert.ThrowsExactly<ApiException>(() => ReadData(claimEditFacts,ClaimEditParts.PaymentEntry|ClaimEditParts.OrthoBanding),part);
				Assert.IsFalse(apiException.Message.Contains("Sample",StringComparison.Ordinal),part);
			}
		}

		///<summary>Read by themselves when a button needs them, as Enter Payment's.</summary>
		[TestMethod]
		public void SeatProcedures_AndTheMedicalEob_ComeWithTheirParts() {
			ScratchDb.Connect(_dbName);
			ClaimEditFacts claimEditFacts=_claimEditDb.GetFacts(_claimEditDb.ClaimNumSent);
			Assert.IsNull(ReadData(claimEditFacts).ListSeatProcedures,"Not asked for is not \"none\".");
			Assert.IsNull(ReadData(claimEditFacts).MedicalEob);
			ClaimEditParts claimEditParts=ClaimEditParts.SeatProcedures|ClaimEditParts.MedicalEob;
			Assert.AreEqual("SeatProcedures,MedicalEob",new ClaimEditQuestion(1,claimEditParts).MakeCall().Query![0].Value);
			Assert.AreEqual(0,ReadData(claimEditFacts,claimEditParts).ListSeatProcedures!.Count);
			claimEditFacts.SeatProcedures.Add(claimEditFacts.Procedures[1]);
			claimEditFacts.SeatProcedures.Add(new OpenPmsDentalBusiness.Procedure { ProcNum=5,ToothNum="",ToothRange="4,5" });
			claimEditFacts.MedicalEobClaims.Add(claimEditFacts.Claim);
			claimEditFacts.EobAttaches.Add(new OpenPmsDentalBusiness.EobAttach { EobAttachNum=9,FileName="eob.pdf" });
			ClaimEditData claimEditData=ReadData(claimEditFacts,claimEditParts);
			List<SeatProcedureRow> listRows=ClaimsSeatDate.GetSeatProcedures(claimEditData.ListSeatProcedures!,new[] { "D2740","" },x => ProcedureCodes.GetStringProcCode(x,doThrowIfMissing:false),x => Providers.GetAbbr(x),
				ToothNumberingNomenclature.Universal,x => x);
			Assert.AreEqual(2,listRows.Count);
			Assert.AreEqual(claimEditFacts.Procedures[1].ProcDate,listRows[0].ProcDate);
			Assert.AreEqual(claimEditFacts.Procedures[1].ProcNum,listRows[0].ProcNum);
			Assert.AreEqual(DateTime.MinValue,listRows[1].ProcDate);
			Assert.AreEqual((claimEditFacts.Claim.ClaimNum,claimEditFacts.Claim.DateService,"Fictional Dental"),claimEditData.MedicalEob!.ListDentalClaims[0]);
			Assert.AreEqual("eob.pdf",claimEditData.MedicalEob.ListEobAttaches[0].FileName);
			foreach(string part in new[] { "SeatProcedures","MedicalEob" }) {
				claimEditFacts.PartMissing=part;
				Assert.ThrowsExactly<ApiException>(() => ReadData(claimEditFacts,claimEditParts),part);
			}
		}

		///<summary>What became of it is not known: the claim is shown, and that row says so.</summary>
		[TestMethod]
		public void TheDelivery_NeverRefusesTheClaim_AndNoneIsNotTheSameAsNotKnown() {
			ScratchDb.Connect(_dbName);
			ClaimEditFacts claimEditFacts=_claimEditDb.GetFacts(_claimEditDb.ClaimNumSent);
			ClaimDeliveryKind GetKind(string state,string partMissing="",bool hasPermission=true) {
				claimEditFacts.DeliveryState=state;
				claimEditFacts.PartMissing=partMissing;
				ClaimEditData claimEditData=ReadData(claimEditFacts);
				return OpenPmsDentalBusiness.Eclaims.OpenPmsApiClaimDelivery.GetStateOfEdit(claimEditData.DeliveryState,claimEditData.Delivery,hasPermission).Kind;
			}
			Assert.AreEqual(ClaimDeliveryKind.NotSentThroughApi,GetKind("NotThroughApi"));
			Assert.AreEqual(ClaimDeliveryKind.NotSentThroughApi,GetKind("NotThroughApi",hasPermission:false),"No row for anybody.");
			Assert.AreEqual(ClaimDeliveryKind.NotKnown,GetKind("NotFound"));
			Assert.AreEqual(ClaimDeliveryKind.NoPermission,GetKind("NotFound",hasPermission:false));
			foreach((string state,string partMissing) in new[] { ("Unknown",""),("Known",""),("Known","Delivery"),("","DeliveryState"),("ANewWord","") }) {
				Assert.AreEqual(ClaimDeliveryKind.Unknown,GetKind(state,partMissing),state+" "+partMissing);
			}
		}

		[TestMethod]
		[Timeout(180000)]
		public void AnAnswerThatIsRefused_TheWindowStaysEmpty_AndNothingCanBeSaved() {
			WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				claimRig.FactsOf(_claimEditDb.ClaimNumSent).PartMissing="Claim.AttachedImages";
				claimRig.Open(_claimEditDb.ClaimNumSent);
				claimRig.WaitUntil(() => claimRig.Notice.Text.StartsWith("The claim cannot be shown now.",StringComparison.Ordinal),"the reason");
				Assert.IsFalse(WindowRig.Get<Control>(claimRig.Window,"butSave").Enabled);
				claimRig.FactsOf(_claimEditDb.ClaimNumSent).PartMissing="";
				claimRig.WaitShown();
				Assert.IsTrue(WindowRig.Get<Control>(claimRig.Window,"butSave").Enabled);
				Assert.IsFalse(claimRig.Notice.Visible);
			});
		}
		#endregion An answer that lacks something

		#region Asking and showing
		[TestMethod]
		[Timeout(180000)]
		public void WhileTheClaimIsOnTheWay_NothingCanBeDone_AndClosingAsksNothing() {
			List<string> listMessages=WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				claimRig.Practice!.HoldReads=holdReads;
				claimRig.Open(_claimEditDb.ClaimNumSent);
				claimRig.WaitUntil(() => claimRig.Notice.Kind==ScreenLoadNoticeKind.Loading,"the notice, which comes after a moment");
				Assert.AreEqual("Loading...",claimRig.Notice.Text);
				Assert.IsFalse(WindowRig.Get<Control>(claimRig.Window,"butSave").Enabled);
				claimRig.Window.Close();
				Assert.IsFalse(claimRig.Window.Visible);
				holdReads.Set();
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
		}

		///<summary>The claim has come, and the list of providers that its filling needs does not. The window closes, asks nothing and stores nothing. A new claim, which its Cancel would delete, is not closed by itself.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(false)]
		[DataRow(true)]
		public void TheFillingGetsNoAnswer_TheWindowCloses_ButNotThatOfANewClaim(bool isNew) {
			List<Exception> listSaid=new List<Exception>();
			List<string> listMessages=WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				Application.ThreadException+=(sender,e) => listSaid.Add(e.Exception);//in place of the rig's: a thread has one
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				claimRig.Practice!.HoldReads=holdReads;
				claimRig.Open(_claimEditDb.ClaimNumSent,isNew:isNew);
				using ListsAway listsAway=new ListsAway(InvalidType.Providers,nameof(Providers));
				holdReads.Set();
				for(int i=0;i<200 && listSaid.Count==0;i++) {
					claimRig.Pump(100);
				}
				claimRig.Pump(500);
				Assert.AreEqual(!isNew,claimRig.Window.IsDisposed,"Closed.");
				Assert.AreEqual(isNew,WindowRig.Get<bool>(claimRig.Window,"_isFilled"));
				Assert.AreEqual("",string.Join(", ",claimRig.TakeCalls().Where(x => !x.StartsWith("GET",StringComparison.Ordinal))));
			});
			Assert.AreEqual("",string.Join(" | ",listMessages),"Nobody is asked.");
			Assert.AreEqual(503,((ApiException)listSaid[0]).Status);
		}

		///<summary>Cancel of a new claim deletes it. With the server away it stays, and the message said only that the server is away. One with a payment couldn't be left at all: Cancel was refused because of the payment,
		///and nobody can save or zero it out then.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(false)]
		[DataRow(true)]
		public void ANewClaim_ClosedWhileTheServerIsAway_IsSaidToStay(bool hasPayment) {
			List<string> listMessages=WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				claimRig.Open(hasPayment ? _claimEditDb.ClaimNumSent : _claimEditDb.ClaimNumSecond,isNew:true);
				claimRig.WaitShown();
				claimRig.Practice!.IsDown=true;
				claimRig.CloseWindow();
				claimRig.Practice.IsDown=false;
			});
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("This new claim was not deleted. It stays in the account.",StringComparison.Ordinal)),string.Join(" | ",listMessages));
		}

		///<summary>The list of referrals is not given: without an answer, or refused to this user. The box stayed empty in silence, and Save stored that there is no ordering referral.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(0)]
		[DataRow(503)]
		[DataRow(403)]
		public void TheOrderingReferral_ThatCannotBeRead_StaysAsItIs(int status) {
			long referralNum=OpenPmsDentalBusiness.Crud.ReferralCrud.Insert(new Referral { LName="Sampleton",FName="Orders" });
			Cache.ClearCaches(InvalidType.Referral);
			WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				Claim claim=claimRig.FactsOf(_claimEditDb.ClaimNumSent).Claim;
				claim.ProvOrderOverride=0;
				claim.OrderingReferralNum=referralNum;
				using ListsAway? listsAway=status==0 ? null : new ListsAway(status,InvalidType.Referral,nameof(Referrals));
				claimRig.Show(_claimEditDb.ClaimNumSent);
				StringAssert.Contains(WindowRig.Get<Control>(claimRig.Window,"textOrderingProviderOverride").Text,status==0 ? "Sampleton" : "cannot be shown now");
				Assert.AreEqual(referralNum,WindowRig.Get<Referral>(claimRig.Window,"_referralOrdering").ReferralNum);
				Assert.IsTrue(WindowRig.Get<Control>(claimRig.Window,"butSave").Enabled);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheClaimIsGone_IsSaid_AndTheWindowCloses() {
			List<string> listMessages=WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				claimRig.Remove(_claimEditDb.ClaimNumSecond);
				claimRig.Open(_claimEditDb.ClaimNumSecond);
				claimRig.WaitUntil(() => !claimRig.Window.Visible,"closed");
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"Claim has been deleted by another user.");
		}

		///<summary>What is typed is the user's: another computer's change fills nothing in again. The save finds out, as before.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void SomebodyElseChangesTheClaim_WhatIsTypedStays() {
			WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				claimRig.Show(_claimEditDb.ClaimNumSent);
				Control textNote=WindowRig.Get<Control>(claimRig.Window,"textNote");
				textNote.Text="Typed here";
				claimRig.FactsOf(_claimEditDb.ClaimNumSent).Claim.ClaimNote="From elsewhere";
				claimRig.Practice!.Change();
				claimRig.TakeCalls();
				WindowRig.Call(claimRig.Window,"Reads_AskAnew");
				claimRig.WaitUntil(() => claimRig.Screen.Shown!.Claim.ClaimNote=="From elsewhere","the newer answer");
				claimRig.Pump(100);
				Assert.AreEqual("Typed here",textNote.Text);
				CollectionAssert.AreEqual(new[] { CallOf(_claimEditDb.ClaimNumSent) },claimRig.TakeCalls());
			});
		}
		#endregion Asking and showing

		#region After a save
		///<summary>The rows again after a dialog: one call for the claim, its rows, the payments and the history together. A dialog that saved nothing costs one too, as it read the database before.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ReadingAgain_IsOneCallForAll_AndADeletedClaimIsNoRows() {
			WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				claimRig.Show(_claimEditDb.ClaimNumSent);
				ClaimEditFacts claimEditFacts=claimRig.FactsOf(_claimEditDb.ClaimNumSent);
				claimEditFacts.ClaimProcs[0].Remarks="Changed remark";
				claimEditFacts.Trackings[0].Note="Changed note";
				claimEditFacts.Payments[0].CheckNum="2002";
				claimRig.Practice!.Change();
				claimRig.TakeCalls();
				WindowRig.Call(claimRig.Window,"RefreshRows");
				typeof(FormClaimEdit).GetMethod("FillGrids",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(claimRig.Window,new object[] { true });
				CollectionAssert.AreEqual(new[] { CallOf(_claimEditDb.ClaimNumSent) },claimRig.TakeCalls());
				string text=claimRig.GetText();
				foreach(string part in new[] { "Changed remark","2002" }) {
					StringAssert.Contains(text,part);
				}
				claimRig.Remove(_claimEditDb.ClaimNumSent);
				WindowRig.Call(claimRig.Window,"RefreshRows");
				Assert.AreEqual(0,WindowRig.Get<List<OpenPmsDentalBusiness.ClaimProc>>(claimRig.Window,"_listClaimProcs").Count);
			});
		}

		///<summary>The API is away for a moment: that is said, and nothing that is shown is lost.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ReadingAgainFails_IsSaid_AndTheRowsStay() {
			List<string> listMessages=WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				claimRig.Show(_claimEditDb.ClaimNumSent);
				int count=WindowRig.Get<List<OpenPmsDentalBusiness.ClaimProc>>(claimRig.Window,"_listClaimProcs").Count;
				claimRig.Practice!.CodeRefusal="forbidden";
				WindowRig.Call(claimRig.Window,"RefreshRows");
				Assert.AreEqual(count,WindowRig.Get<List<OpenPmsDentalBusiness.ClaimProc>>(claimRig.Window,"_listClaimProcs").Count);
				Assert.IsTrue(count>0);
				Assert.IsFalse((bool)typeof(FormClaimEdit).GetMethod("IsClaimDeleted",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(claimRig.Window,null)!,"No answer does not say that it was deleted.");
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"The claim could not be read again");
		}

		///<summary>Around a save the program reads the claim several times (what it was, what it is, the rows). One answer serves until something is sent.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhileTheWindowSaves_TheClaimIsAskedForOnce_UntilASaveGoesOut() {
			WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				claimRig.Show(_claimEditDb.ClaimNumSent);
				claimRig.TakeCalls();
				using(claimRig.Screen.BeginSaves()) {
					Claims.GetClaim(_claimEditDb.ClaimNumSent);
					Assert.IsNotNull(ClaimReads.Read(_claimEditDb.ClaimNumSent));
					Assert.IsNull(claimRig.Screen.BeginSaves(),"One write inside another is the same.");
				}
				Assert.AreEqual(1,claimRig.TakeCalls().Count);
				Claims.GetClaim(_claimEditDb.ClaimNumSent);
				Claims.GetClaim(_claimEditDb.ClaimNumSent);
				Assert.AreEqual(2,claimRig.TakeCalls().Count,"Without a save open, each reads what is there now.");
				Assert.IsNotNull(claimRig.Screen.GetNow());
				Assert.AreEqual(1,claimRig.TakeCalls().Count);
				Claim claimA=Claims.GetClaim(_claimEditDb.ClaimNumSent);
				Assert.AreNotSame(claimA,Claims.GetClaim(_claimEditDb.ClaimNumSent),"Each caller has its own copy to change.");
				Assert.IsNull(Claims.GetClaim(987654321));
			});
		}

		///<summary>A payment typed into the grid, and Save at once: the window has read the rows after its payment, and its screen is still the one before it. The save reads once more and goes.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void SaveRightAfterThePaymentOfTheWindow_IsNotTakenForSomebodyElses() {
			WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				ClaimEditFacts claimEditFacts=claimRig.FactsOf(_claimEditDb.ClaimNumSent);
				claimRig.Kit!.Server.Claims=new FakeClaimsApi();
				claimRig.Kit.Server.Claims.Answer("saveClaimEdit",call => call.IfMatch==claimEditFacts.ETag
					? FakeClaimsApi.Json(200,new OpenPmsDentalBusiness.Api.Claim { ClaimNum=_claimEditDb.ClaimNumSent })
					: FakeClaimsApi.Problem(412,"precondition_failed","The claim was changed",null,null,null));
				ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
				try {
					claimRig.Show(_claimEditDb.ClaimNumSent);
					claimEditFacts.ClaimProcs[0].InsPayAmt+=10;
					claimEditFacts.ClaimProcs[0].SecDateTEdit=claimEditFacts.ClaimProcs[0].SecDateTEdit.AddMinutes(1);
					claimEditFacts.ETag="\"after\"";
					claimRig.Practice!.Change();
					WindowRig.Call(claimRig.Window,"RefreshRows");//without a message handled since: the screen is not drawn anew
					ClaimRowsKnown claimRowsKnown=WindowRig.Get<ClaimRowsKnown>(claimRig.Window,"_claimRowsKnown");
					Assert.IsTrue(claimRowsKnown.IsChanged(claimRig.Screen.Shown!.LoadData.ListClaimProcs.FindAll(x => x.ClaimNum==_claimEditDb.ClaimNumSent)),"The screen is older than the rows.");
					Claim claim=claimEditFacts.Claim.Copy();
					bool isSaved;
					string errorText;
					using(claimRig.Screen.BeginSaves(isAsShown:true)) {
						isSaved=ClaimsEditRouted.SaveClaim(claim,null,null,null,null,x => null,out errorText,out _,claimSeen:new ClaimSeen(claim),claimRowsKnown:claimRowsKnown);
					}
					Assert.IsTrue(isSaved,errorText);
					Assert.AreEqual("\"after\"",claimRig.Kit.Server.Claims.Calls.Last(x => x.OperationId=="saveClaimEdit").IfMatch);
					//Somebody else's payment is still found: it changes the claim's version too, and the claim that the first save brought goes no more.
					claimEditFacts.ClaimProcs[0].SecDateTEdit=claimEditFacts.ClaimProcs[0].SecDateTEdit.AddMinutes(1);
					claimEditFacts.ETag="\"later\"";
					using(claimRig.Screen.BeginSaves(isAsShown:true)) {
						Assert.IsFalse(ClaimsEditRouted.SaveClaim(claim,null,null,null,null,x => null,out _,out _,claimSeen:new ClaimSeen(claim),claimRowsKnown:claimRowsKnown));
					}
					Assert.IsTrue(claimRowsKnown.IsSaveRefused,"For its rows.");
				}
				finally {
					ApiClaims.FuncGetSessionOverride=null;
				}
			});
		}

		///<summary>The API deletes a preauthorization's EOBs with the claim, once nothing refuses it. The program deleted them first: when the claim was refused then, for example since a payment came, they were gone.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(true)]
		[DataRow(false)]
		public void DeleteOfAPreauthorization_LeavesItsEobsToTheApi(bool isRefused) {
			List<string> listMessages=new List<string>();
			List<string> listDeletes=new List<string>();
			long eobAttachNum=0;
			long groupPermNum=0;
			bool isWindowOpen=false;
			//The questions of Delete.
			bool PressOk(Form form) {
				IEnumerable<Control> ListAll(Control control) => control.Controls.Cast<Control>().SelectMany(x => ListAll(x).Prepend(x));
				System.Windows.Forms.Button? button=ListAll(form).OfType<System.Windows.Forms.Button>().FirstOrDefault(x => x.Text.Replace("&","")=="OK");
				if(button==null) {
					return false;
				}
				form.BeginInvoke(new Action(() => button.PerformClick()));
				return true;
			}
			try {
				listMessages=WindowRig.Run(() => {
					using ClaimRig claimRig=new ClaimRig(isApi:true);
					groupPermNum=OpenPmsDentalBusiness.Crud.GroupPermissionCrud.Insert(new GroupPermission { UserGroupNum=Security.CurUser.GetGroups()[0].UserGroupNum,PermType=EnumPermType.ImageDelete });
					Cache.Refresh(InvalidType.Security);
					eobAttachNum=OpenPmsDentalBusiness.Crud.EobAttachCrud.Insert(new EobAttach { ClaimNumPreAuth=_claimEditDb.ClaimNumPreAuth,FileName="Example_1.pdf",DateTCreated=DateTime.Today });
					ClaimEditFacts claimEditFacts=claimRig.FactsOf(_claimEditDb.ClaimNumPreAuth);
					FakeClaimsApi fakeClaimsApi=claimRig.Kit!.Server.Claims=new FakeClaimsApi();
					fakeClaimsApi.Answer("saveClaimEdit",call => FakeClaimsApi.Json(200,new OpenPmsDentalBusiness.Api.Claim { ClaimNum=_claimEditDb.ClaimNumPreAuth }));
					fakeClaimsApi.Answer("getClaim",call => FakeClaimsApi.Json(200,new OpenPmsDentalBusiness.Api.Claim { ClaimNum=_claimEditDb.ClaimNumPreAuth },claimEditFacts.ETag));
					fakeClaimsApi.Answer("deleteClaimWithProcedures",call => {
						lock(listDeletes) {
							listDeletes.Add("claim");
						}
						return isRefused ? FakeClaimsApi.Problem(409,"claim_delete_refused","The claim cannot be deleted",null,"You cannot delete this claim while any insurance checks are attached.")
							: new FakeAnswer { Status=204,Body="" };
					});
					Func<RecordedRequest,FakeRawAnswer?>? funcRaw=claimRig.Kit.Server.FuncRaw;
					claimRig.Kit.Server.FuncRaw=x => {
						if(x.PathAndQuery.StartsWith("/api/v1/claims/ToSend",StringComparison.Ordinal)) {//the window's save looks whether it waits to be sent
							return new FakeRawAnswer { Status=200,DictHeaders={ ["Openpms-As-Of"]="s1."+claimRig.Practice!.Num.ToString(CultureInfo.InvariantCulture) },Body=System.Text.Encoding.UTF8.GetBytes("{\"Items\":[]}") };
						}
						if(!x.PathAndQuery.StartsWith("/api/v1/eobattaches/",StringComparison.Ordinal)) {
							return funcRaw?.Invoke(x);
						}
						if(x.Method=="DELETE") {
							lock(listDeletes) {
								listDeletes.Add("EOB");
							}
							return new FakeRawAnswer { Status=204,Body=Array.Empty<byte>() };
						}
						return new FakeRawAnswer { Status=200,DictHeaders={ ["ETag"]="\"eob\"" },Body=System.Text.Encoding.UTF8.GetBytes(new JsonObject { ["EobAttachNum"]=eobAttachNum,["ClaimNumPreAuth"]=_claimEditDb.ClaimNumPreAuth }.ToJsonString()) };
					};
					ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
					Func<ApiArea,bool>? funcIsRoutedBefore=ApiRouting.FuncIsRoutedOverride;
					ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims || x==ApiArea.Images;
					try {
						Assert.IsTrue(ClaimL.TryDeletePreAuthEobs(claimEditFacts.Claim),"Send Claims' Delete goes on after the question, and leaves them too.");
						claimRig.Show(_claimEditDb.ClaimNumPreAuth);
						WindowRig.Call(claimRig.Window,"butDelete_Click");
						isWindowOpen=claimRig.Window.Visible;
						if(isWindowOpen) {
							claimRig.CloseWindow();
						}
					}
					finally {
						ApiClaims.FuncGetSessionOverride=null;
						ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
					}
				},PressOk);
			}
			finally {
				ScratchDb.Connect(_dbName);
				DataCore.NonQ("DELETE FROM eobattach WHERE EobAttachNum="+eobAttachNum.ToString(CultureInfo.InvariantCulture));
				DataCore.NonQ("DELETE FROM grouppermission WHERE GroupPermNum="+groupPermNum.ToString(CultureInfo.InvariantCulture));
				Cache.Refresh(InvalidType.Security);
			}
			string messages=string.Join(" | ",listMessages);
			StringAssert.Contains(messages,"EOBs attached to this preauthorization: 1");
			Assert.AreEqual("claim",string.Join(", ",listDeletes),"The API's delete of the claim takes them. Said: "+messages);
			Assert.AreEqual(isRefused,isWindowOpen,messages);
			Assert.AreEqual(isRefused,messages.Contains("any insurance checks are attached",StringComparison.Ordinal),messages);
		}

		#region A payment and the claim in one go
		///<summary>What Save sent for the claim, what was said, and what stands in the note's box afterwards. change: what somebody else does between the payment and the claim's own save, "" for nothing; "place": the
		///claim's place of service was changed in the window, and the API refuses it; "lost": the payment gets no answer and is not sent again, and the claim is deleted before the next Save.</summary>
		private static (List<string> listSaves,List<string> listMessages,int countPayments,string note) PayAndSave(string way,bool isClaimBroughtByPayment,string change) {
			List<string> listSaves=new List<string>();
			int countPayments=0;
			string note="";
			List<string> listMessages=WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				ClaimEditFacts claimEditFacts=claimRig.FactsOf(_claimEditDb.ClaimNumSent);
				claimEditFacts.Claim=claimEditFacts.Claim.Copy();
				claimEditFacts.Claim.ClaimStatus="S";
				claimEditFacts.Claim.DateReceived=DateTime.MinValue;
				claimEditFacts.Claim.ClaimNote="";
				FakeClaimsApi fakeClaimsApi=claimRig.Kit!.Server.Claims=new FakeClaimsApi();
				fakeClaimsApi.Answer("receiveClaimPayment",call => {
					countPayments++;
					if(change=="lost") {
						return FakeClaimsApi.Problem(500,"internal_error","Something went wrong",null,null,null);
					}
					JsonArray jsonArray=call.BodyJson!["Procedures"]!.AsArray();
					foreach(ClaimProc claimProc in claimEditFacts.ClaimProcs.FindAll(x => x.Status==ClaimProcStatus.NotReceived)) {
						claimProc.Status=ClaimProcStatus.Received;
						claimProc.InsPayAmt=(double)(jsonArray.FirstOrDefault(x => x!["ClaimProcNum"]!.GetValue<long>()==claimProc.ClaimProcNum)?["InsPayAmt"]?.GetValue<decimal>()??0);
						claimProc.DateCP=DateTime.Today;
						claimProc.SecDateTEdit=claimProc.SecDateTEdit.AddMinutes(1);
					}
					claimEditFacts.Claim=claimEditFacts.Claim.Copy();
					claimEditFacts.Claim.ClaimStatus="R";
					claimEditFacts.Claim.DateReceived=DateTime.Today;
					claimEditFacts.ETag="\"paid\"";
					claimRig.Practice!.Change();
					return FakeClaimsApi.Json(200,new OpenPmsDentalBusiness.Api.Claim { ClaimNum=_claimEditDb.ClaimNumSent });
				});
				fakeClaimsApi.Answer("saveClaimEdit",call => {
					if(!call.Path.Contains(_claimEditDb.ClaimNumSent.ToString(CultureInfo.InvariantCulture),StringComparison.Ordinal)) {
						return FakeClaimsApi.Json(200,new OpenPmsDentalBusiness.Api.Claim());//the next insurance's
					}
					listSaves.Add(call.IfMatch+" "+call.Body);
					if(change=="deleted" || change=="lost") {
						claimRig.Remove(_claimEditDb.ClaimNumSent);
						claimRig.Practice!.Change();
						return FakeClaimsApi.Problem(404,"not_found","Not found",null,null,null);
					}
					if(change!="" && listSaves.Count==1) {
						if(change=="note") {
							claimEditFacts.Claim=claimEditFacts.Claim.Copy();
							claimEditFacts.Claim.ClaimNote="Somebody else's";
						}
						else {
							claimEditFacts.ClaimProcs[0].InsPayAmt+=10;
							claimEditFacts.ClaimProcs[0].SecDateTEdit=claimEditFacts.ClaimProcs[0].SecDateTEdit.AddMinutes(1);
						}
						claimEditFacts.ETag="\"theirs\"";
						claimRig.Practice!.Change();
					}
					return call.IfMatch==claimEditFacts.ETag ? FakeClaimsApi.Json(200,new OpenPmsDentalBusiness.Api.Claim { ClaimNum=_claimEditDb.ClaimNumSent })
						: FakeClaimsApi.Problem(412,"precondition_failed","The claim was changed",null,null,null);
				});
				ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
				Func<ApiArea,bool>? funcIsRoutedBefore=ApiRouting.FuncIsRoutedOverride;
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims || (change=="place" && x==ApiArea.Procedures);
				Func<RecordedRequest,FakeRawAnswer?>? funcRaw=claimRig.Kit.Server.FuncRaw;
				if(change=="place") {
					claimRig.Kit.Server.FuncRaw=x => countPayments>0 && x.PathAndQuery.Contains("/procedurelogs/",StringComparison.Ordinal)//the change, and the procedures that it looks at first
						? new FakeRawAnswer { Status=403,ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes(new JsonObject { ["status"]=403,["code"]="permission_denied",
							["title"]="Not authorized",["detail"]="Not authorized for: Claim Sent Edit" }.ToJsonString()) }
						: funcRaw?.Invoke(x);
				}
				Func<string,RecordedRequest,string,string?>? funcScreen=claimRig.Kit.Server.FuncScreen;
				claimRig.Kit.Server.FuncScreen=(header,recordedRequest,answer) => isClaimBroughtByPayment ? funcScreen!(header,recordedRequest,answer) : null;
				try {
					claimRig.Show(_claimEditDb.ClaimNumSent);
					Control textNote=WindowRig.Get<Control>(claimRig.Window,"textNote");
					if(way=="typed") {
						typeof(FormClaimEdit).GetMethod("PayInPlace_StageReceiving",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(claimRig.Window,null);
						typeof(FormClaimEdit).GetMethod("PayInPlace_RefreshRowTexts",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(claimRig.Window,new object[] { -1,-1 });
					}
					else {
						WindowRig.Call(claimRig.Window,"butPayProc_Click");
					}
					textNote.Text="Typed before Save";
					if(change=="place") {
						OpenPmsDental.UI.ComboBox comboPlaceService=WindowRig.Get<OpenPmsDental.UI.ComboBox>(claimRig.Window,"comboPlaceService");
						comboPlaceService.SelectedIndex=(int)(comboPlaceService.SelectedIndex==(int)OpenPmsDentalBusiness.PlaceOfService.PatientsHome ? OpenPmsDentalBusiness.PlaceOfService.Office : OpenPmsDentalBusiness.PlaceOfService.PatientsHome);
					}
					WindowRig.Call(claimRig.Window,"butSave_Click");//in one go: what the payment brought is not drawn yet
					if(change=="lost") {
						typeof(FormClaimEdit).GetMethod("PayInPlace_Discard",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(claimRig.Window,null);
						typeof(FormClaimEdit).GetField("_isOkSave",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(claimRig.Window,true);
						typeof(FormClaimEdit).GetMethod("UpdateClaim",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(claimRig.Window,null);//Save, without its questions
					}
					note=claimRig.Window.IsDisposed ? "" : textNote.Text;
				}
				finally {
					ApiClaims.FuncGetSessionOverride=null;
					ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
				}
			},form => {
				if(!(form is FormClaimPayTotal)) {
					return false;
				}
				WindowRig.Call(form,"butSave_Click");
				return form.DialogResult==DialogResult.OK;
			});
			return (listSaves,listMessages,countPayments,note);
		}

		///<summary>The payment that Save stores first, or one entered just before, makes the claim Received with today's date. The claim's own save took that for somebody else's change ("the program changed this too: Claim
		///Status, Date Received"), said that nothing was saved, and the note typed beside it was lost. With and without the claim in the payment's answer.</summary>
		[TestMethod]
		[Timeout(240000)]
		[DataRow("typed",true)]
		[DataRow("typed",false)]
		[DataRow("By Procedure",true)]
		[DataRow("By Procedure",false)]
		public void APaymentAndTheClaim_SavedInOneGo_AreBothSaved(string way,bool isClaimBroughtByPayment) {
			(List<string> listSaves,List<string> listMessages,int countPayments,string note)=PayAndSave(way,isClaimBroughtByPayment,"");
			string messages=string.Join(" | ",listMessages);
			Assert.IsFalse(messages.Contains("the program changed this too",StringComparison.Ordinal) || messages.Contains("othing was saved",StringComparison.Ordinal),messages);
			Assert.AreEqual(1,countPayments,messages);
			Assert.AreEqual(1,listSaves.Count,messages);
			StringAssert.StartsWith(listSaves[0],"\"paid\" ","With the version that the payment left.");
			JsonNode jsonNodeClaim=JsonNode.Parse(listSaves[0].Substring(listSaves[0].IndexOf(' ',StringComparison.Ordinal)))!["Claim"]!;
			Assert.AreEqual("Typed before Save",(string?)jsonNodeClaim["ClaimNote"]);
			Assert.AreEqual("R",(string?)jsonNodeClaim["ClaimStatus"]);
			StringAssert.StartsWith((string?)jsonNodeClaim["DateReceived"],DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
		}

		///<summary>Somebody else writes the claim's note, or enters a payment, between the window's payment and its own save: nothing of theirs is written over, and it is said that the payment is saved and the rest is not.</summary>
		[TestMethod]
		[Timeout(240000)]
		[DataRow("note","The payment that you typed is saved. The rest of the claim is not: while this window was open, the program changed this too: Claim Note.")]
		[DataRow("payment","The payment that you typed is saved. The rest of the claim is not: it was changed after this window read it, for example by another payment that arrived.")]
		public void APaymentAndTheClaim_AndSomebodyElseBetween_IsRefused_AndThePaymentIsSaidToBeSaved(string change,string text) {
			(List<string> listSaves,List<string> listMessages,int countPayments,string note)=PayAndSave("typed",isClaimBroughtByPayment:true,change);
			string messages=string.Join(" | ",listMessages);
			StringAssert.Contains(messages,text);
			Assert.IsFalse(messages.Contains("othing was saved",StringComparison.Ordinal),messages);
			Assert.AreEqual(1,countPayments,messages);
			Assert.AreEqual(1,listSaves.Count,"Refused by its version, and not sent again: "+messages);
			Assert.AreEqual("Typed before Save",note,"It stays to be copied.");
		}

		///<summary>The claim is deleted between the payment and the claim's own save: "Nothing was saved" sent staff to enter the payment once more. Entered with By Procedure just before, too.</summary>
		[TestMethod]
		[Timeout(240000)]
		[DataRow("typed")]
		[DataRow("By Procedure")]
		public void APayment_AndTheClaimDeletedAfterIt_IsSaidToHaveBeenSaved(string way) {
			(List<string> _,List<string> listMessages,int countPayments,string _)=PayAndSave(way,isClaimBroughtByPayment:true,"deleted");
			string messages=string.Join(" | ",listMessages);
			Assert.AreEqual(1,countPayments,messages);
			StringAssert.Contains(messages,"Somebody else deleted this claim while this window was open. A payment that you entered here had been saved before that");
			Assert.IsFalse(messages.Contains("othing was saved",StringComparison.Ordinal),messages);
		}

		///<summary>Nobody knows whether the payment was saved: neither that it was, nor "Nothing was saved".</summary>
		[TestMethod]
		[Timeout(240000)]
		public void APaymentWithoutAnAnswer_AndTheClaimDeletedAfterIt_IsSaidToBeUnknown() {
			(List<string> _,List<string> listMessages,int countPayments,string _)=PayAndSave("typed",isClaimBroughtByPayment:true,"lost");
			string messages=string.Join(" | ",listMessages);
			Assert.IsTrue(countPayments>0,messages);
			StringAssert.Contains(messages,"It isn't known whether the payment that you entered here was saved before that");
			Assert.IsFalse(messages.Contains("Nothing was saved, and the window closes",StringComparison.Ordinal),messages);
		}

		///<summary>By Total whose total row was deleted in its own window receives the procedures and is no payment; an entry with a row is one.</summary>
		[TestMethod]
		public void OnlyAnEntryWithRows_CountsAsAPaymentOfTheWindow() {
			Assert.AreEqual(0,ClaimsPaymentRouted.MakeByTotalWithoutTotalRow().Procedures?.Count??0);
			string source=ApiAreaTests.ReadSource("OpenPmsDental","Forms","FormClaimEdit.ClaimsMove.cs").Replace("\r\n","\n");
			StringAssert.Contains(source,"if(claimPaymentEntry.Procedures?.Count>0) {");
			Assert.AreEqual(2,source.Split("_countPayStored").Length-1,"Counted there alone, and asked once.");
		}

		///<summary>The place of service goes before the claim. Refused, the claim is not saved, but the payment is, which nobody was told.</summary>
		[TestMethod]
		[Timeout(240000)]
		public void APayment_AndThePlaceOfServiceRefusedAfterIt_IsSaidToBeSaved() {
			(List<string> listSaves,List<string> listMessages,int countPayments,string note)=PayAndSave("typed",isClaimBroughtByPayment:true,"place");
			string messages=string.Join(" | ",listMessages);
			Assert.AreEqual(1,countPayments,messages);
			Assert.AreEqual(0,listSaves.Count,messages);
			StringAssert.Contains(messages,"The payment that you typed is saved. This is about the rest of the claim:\r\nNot authorized");//for which right depends on what is asked first
			Assert.AreEqual("Typed before Save",note,"The window stays open.");
		}

		///<summary>What is kept for a save can be older than the window's own last write. A refusal never rests on it: the claim is read first.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ARefusal_NeverRestsOnTheClaimAsItWasKept() {
			WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				ClaimEditFacts claimEditFacts=claimRig.FactsOf(_claimEditDb.ClaimNumSent);
				claimEditFacts.Claim=claimEditFacts.Claim.Copy();
				claimEditFacts.Claim.ClaimStatus="S";
				claimRig.Kit!.Server.Claims=new FakeClaimsApi();
				claimRig.Kit.Server.Claims.Answer("saveClaimEdit",call => FakeClaimsApi.Json(200,new OpenPmsDentalBusiness.Api.Claim { ClaimNum=_claimEditDb.ClaimNumSent }));
				ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
				try {
					claimRig.Show(_claimEditDb.ClaimNumSent);
					Claim claimBefore=claimEditFacts.Claim;
					ClaimSeen claimSeen=new ClaimSeen(claimBefore);
					Claim claimPaid=claimBefore.Copy();
					claimPaid.ClaimStatus="R";
					claimSeen.BeforeOwnWrite(claimBefore);
					claimSeen.AfterOwnWrite(claimPaid);
					claimEditFacts.Claim=claimPaid;
					claimEditFacts.ETag="\"paid\"";
					claimRig.Practice!.Change();
					bool isSaved;
					string errorText;
					using(claimRig.Screen.BeginSaves(isAsShown:true)) {
						isSaved=ClaimsEditRouted.SaveClaim(claimPaid.Copy(),null,null,null,null,x => null,out errorText,out _,claimSeen:claimSeen);
					}
					Assert.IsTrue(isSaved,errorText);
					Assert.AreEqual("\"paid\"",claimRig.Kit.Server.Claims.Calls.Last(x => x.OperationId=="saveClaimEdit").IfMatch);
				}
				finally {
					ApiClaims.FuncGetSessionOverride=null;
				}
			});
		}
		///<summary>Two imports, one after the other, while the claim is open: the first is on the screen, the second is found by the version. The number of the first counted as typed here, and the save was refused.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TwoImportsMeanwhile_TheSecondOneIsKept_AndTheSaveGoes() {
			WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				ClaimEditFacts claimEditFacts=claimRig.FactsOf(_claimEditDb.ClaimNumSent);
				claimEditFacts.Claim=claimEditFacts.Claim.Copy();
				claimEditFacts.Claim.OrigRefNum="";
				List<string> listVersions=new List<string>();
				claimRig.Kit!.Server.Claims=new FakeClaimsApi();
				claimRig.Kit.Server.Claims.Answer("saveClaimEdit",call => {
					listVersions.Add(call.IfMatch);
					return call.IfMatch==claimEditFacts.ETag ? FakeClaimsApi.Json(200,new OpenPmsDentalBusiness.Api.Claim { ClaimNum=_claimEditDb.ClaimNumSent })
						: FakeClaimsApi.Problem(412,"precondition_failed","The claim was changed",null,null,null);
				});
				ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
				void Import(string origRefNum) {
					claimEditFacts.Claim=claimEditFacts.Claim.Copy();
					claimEditFacts.Claim.OrigRefNum=origRefNum;
					claimEditFacts.ETag="\""+origRefNum+"\"";
					claimRig.Practice!.Change();
				}
				try {
					claimRig.Show(_claimEditDb.ClaimNumSent);
					Claim claim=claimEditFacts.Claim.Copy();
					ClaimSeen claimSeen=new ClaimSeen(claim);
					Import("SYN-A");
					claimRig.Screen.Ask(isAnew:true);
					claimRig.WaitUntil(() => claimRig.Screen.Shown?.Claim.OrigRefNum=="SYN-A","the first import on the screen");
					Import("SYN-B");//and nobody tells the window
					bool isSaved;
					string errorText;
					using(claimRig.Screen.BeginSaves(isAsShown:true)) {
						isSaved=ClaimsEditRouted.SaveClaim(claim,null,null,null,null,x => null,out errorText,out _,claimSeen:claimSeen);
					}
					Assert.IsTrue(isSaved,errorText);
					Assert.AreEqual("\"SYN-A\" \"SYN-B\"",string.Join(" ",listVersions));
					Assert.AreEqual("SYN-B",claim.OrigRefNum);
				}
				finally {
					ApiClaims.FuncGetSessionOverride=null;
				}
			});
		}

		///<summary>The same through the window's own save, which took the number over before the comparison. And after a Preview the window has read the number while the box is still empty: the empty box is nobody's
		///change, and is never written over the number.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(false)]
		[DataRow(true)]
		public void AnImportsNumber_IsKeptByTheWindowsSave_AndShownAfterIt(bool isReadAgainBefore) {
			WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				ClaimEditFacts claimEditFacts=claimRig.FactsOf(_claimEditDb.ClaimNumSent);
				claimEditFacts.Claim=claimEditFacts.Claim.Copy();
				claimEditFacts.Claim.OrigRefNum="";
				List<string> listSent=new List<string>();
				claimRig.Kit!.Server.Claims=new FakeClaimsApi();
				claimRig.Kit.Server.Claims.Answer("saveClaimEdit",call => {
					listSent.Add(JsonNode.Parse(call.Body)!["OrigRefNum"]!.GetValue<string>());
					return call.IfMatch==claimEditFacts.ETag ? FakeClaimsApi.Json(200,new OpenPmsDentalBusiness.Api.Claim { ClaimNum=_claimEditDb.ClaimNumSent })
						: FakeClaimsApi.Problem(412,"precondition_failed","The claim was changed",null,null,null);
				});
				ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
				Func<ApiArea,bool>? funcIsRoutedBefore=ApiRouting.FuncIsRoutedOverride;
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
				void Import(string origRefNum) {
					claimEditFacts.Claim=claimEditFacts.Claim.Copy();
					claimEditFacts.Claim.OrigRefNum=origRefNum;
					claimEditFacts.ETag="\""+origRefNum+"\"";
					claimRig.Practice!.Change();
				}
				object? Invoke(string method) {
					return typeof(FormClaimEdit).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(claimRig.Window,null);
				}
				try {
					claimRig.Show(_claimEditDb.ClaimNumSent);
					TextBox textBox=WindowRig.Get<TextBox>(claimRig.Window,"textOrigRefNum");
					Import("SYN-A");
					claimRig.Screen.Ask(isAnew:true);
					claimRig.WaitUntil(() => claimRig.Screen.Shown?.Claim.OrigRefNum=="SYN-A","the first import on the screen");
					if(isReadAgainBefore) {
						Assert.IsTrue((bool)Invoke("RefreshClaimAndRows")!);
					}
					else {
						Import("SYN-B");//and nobody tells the window
					}
					Assert.AreEqual("",textBox.Text);
					typeof(FormClaimEdit).GetField("_isOkSave",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(claimRig.Window,true);
					Assert.IsNotNull(Invoke("UpdateClaim"),"Not refused.");
					string origRefNumLast=isReadAgainBefore ? "SYN-A" : "SYN-B";
					Assert.AreEqual(origRefNumLast,listSent.Last());
					Assert.AreEqual(origRefNumLast,textBox.Text);
					//Cleared by a person who saw it: that is saved
					textBox.Text="";
					Assert.IsNotNull(Invoke("UpdateClaim"),"Not refused.");
					Assert.AreEqual("",listSent.Last());
				}
				finally {
					ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
					ApiClaims.FuncGetSessionOverride=null;
				}
			});
		}

		///<summary>The save went and its answer was lost; the person types on in the same box. What stands there now is their own.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ASaveWithoutAnAnswer_ThatWent_IsNotTakenForSomebodyElses() {
			WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				ClaimEditFacts claimEditFacts=claimRig.FactsOf(_claimEditDb.ClaimNumSent);
				bool isAnswerLost=true;
				claimRig.Kit!.Server.Claims=new FakeClaimsApi();
				claimRig.Kit.Server.Claims.Answer("saveClaimEdit",call => {
					claimEditFacts.Claim=claimEditFacts.Claim.Copy();
					claimEditFacts.Claim.ClaimNote=JsonNode.Parse(call.Body)!["Claim"]!["ClaimNote"]!.GetValue<string>();
					claimRig.Practice!.Change();
					return isAnswerLost ? FakeClaimsApi.Problem(500,"internal_error","Something went wrong",null,null,null)
						: FakeClaimsApi.Json(200,new OpenPmsDentalBusiness.Api.Claim { ClaimNum=_claimEditDb.ClaimNumSent });
				});
				ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
				try {
					claimRig.Show(_claimEditDb.ClaimNumSent);
					Claim claim=claimEditFacts.Claim.Copy();
					ClaimSeen claimSeen=new ClaimSeen(claim);
					claim.ClaimNote="first words";
					Assert.IsFalse(ClaimsEditRouted.SaveClaim(claim,null,null,null,null,x => null,out _,out _,claimSeen:claimSeen));
					isAnswerLost=false;
					claim.ClaimNote="first words, and more";
					Assert.IsTrue(ClaimsEditRouted.SaveClaim(claim,null,null,null,null,x => null,out string errorText,out _,claimSeen:claimSeen),errorText);
					Assert.AreEqual("first words, and more",claimEditFacts.Claim.ClaimNote);
				}
				finally {
					ApiClaims.FuncGetSessionOverride=null;
				}
			});
		}
		#endregion A payment and the claim in one go

		///<summary>Print and Send save the claim first, and what that save brought was taken for the claim as it is after the print or the send. The server can have received it meanwhile, as no payment: then the question
		///about the next insurance's claim did not come, and the window behind the preview showed the old status. With nothing written since the save, the claim is not asked for again (CLICKS).</summary>
		[TestMethod]
		[Timeout(240000)]
		[DataRow("print")]
		[DataRow("send")]
		[DataRow("print from the preview")]
		[DataRow("")]
		public void AfterAPrintOrASend_TheClaimIsTakenAsItIsThen(string way) {
			WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				ClaimEditFacts claimEditFacts=claimRig.FactsOf(_claimEditDb.ClaimNumSent);
				claimEditFacts.Claim=claimEditFacts.Claim.Copy();
				claimEditFacts.Claim.ClaimStatus="W";
				claimEditFacts.Claim.InsPayAmt=0;
				claimEditFacts.ClaimProcs.ForEach(x => {
					x.Status=ClaimProcStatus.NotReceived;
					x.InsPayAmt=0;
				});
				FakeAnswer Receive(object answer) {
					claimEditFacts.Claim=claimEditFacts.Claim.Copy();
					claimEditFacts.Claim.ClaimStatus="R";
					claimEditFacts.Claim.DateReceived=DateTime.Today;
					claimEditFacts.ClaimProcs.ForEach(x => {
						x.Status=ClaimProcStatus.Received;
						x.DateCP=DateTime.Today;
						x.SecDateTEdit=x.SecDateTEdit.AddMinutes(1);
					});
					claimEditFacts.ETag="\"received\"";
					claimRig.Practice!.Change();
					return FakeClaimsApi.Json(200,answer);
				}
				FakeClaimsApi fakeClaimsApi=claimRig.Kit!.Server.Claims=new FakeClaimsApi();
				fakeClaimsApi.AnswerJson("saveClaimEdit",new OpenPmsDentalBusiness.Api.Claim { ClaimNum=_claimEditDb.ClaimNumSent });
				fakeClaimsApi.Answer("markClaimsPrinted",call => Receive(new { }));
				fakeClaimsApi.Answer("sendClaims",call => Receive(new ClaimSendResult { BatchNumber=1,Claims=new List<OpenPmsDentalBusiness.Api.Claim> { new OpenPmsDentalBusiness.Api.Claim { ClaimNum=_claimEditDb.ClaimNumSent } } }));
				ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
				Func<ApiArea,bool>? funcIsRoutedBefore=ApiRouting.FuncIsRoutedOverride;
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
				ClaimsSendRouted.FuncReadClaimWithProcsOverride=x => (claimEditFacts.Claim.Copy(),claimEditFacts.ClaimProcs.ToList());
				try {
					claimRig.Show(_claimEditDb.ClaimNumSent);
					object? Invoke(string method,params object?[] arrayArgs) {
						return typeof(FormClaimEdit).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(claimRig.Window,arrayArgs);
					}
					Claim claim=claimEditFacts.Claim.Copy();
					ClaimRowsKnown claimRowsKnown=WindowRig.Get<ClaimRowsKnown>(claimRig.Window,"_claimRowsKnown");
					string errorText="";
					Assert.IsTrue((bool)Invoke("OwnRowsWrite",(Func<bool>)(() => ClaimsEditRouted.SaveClaim(claim,null,null,null,null,x => null,out errorText,out _,claimSeen:new ClaimSeen(claim),claimRowsKnown:claimRowsKnown)),
						null)!,errorText);
					if(way=="send") {
						ApiClaims.SendClaims(new List<long> { _claimEditDb.ClaimNumSent },x => null);
					}
					else if(way!="") {
						Assert.IsTrue(new ClaimPrintJob().Mark(_claimEditDb.ClaimNumSent,"W",claim.PatNum));
					}
					claimRig.TakeCalls();
					if(way=="print from the preview") {
						Assert.IsTrue((bool)Invoke("RefreshClaimAndRows")!);
						Assert.AreEqual("R",WindowRig.Get<Claim>(claimRig.Window,"_claim").ClaimStatus);
						return;
					}
					if(way!="") {
						Assert.IsTrue((bool)Invoke("ReceiveAsNoPaymentIfNeeded")!,"What follows a received claim is asked.");
						return;
					}
					Assert.AreEqual("W",((Claim)Invoke("GetClaimAfterSave")!).ClaimStatus);
					Assert.AreEqual(0,claimRig.TakeCalls().Count,"Save is no slower.");
				}
				finally {
					ClaimsSendRouted.FuncReadClaimWithProcsOverride=null;
					ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
					ApiClaims.FuncGetSessionOverride=null;
				}
			});
		}

		///<summary>The API went away during a save of the window, which stayed open, and is back: a payment typed into the grid is saved at once, with the times of the rows as they were read. The rows on the screen had lost
		///them, and staff read that another user had changed the claim, and typed it again. A row that was changed since is still refused.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void APaymentTypedAfterASaveWithoutTheApi_IsSaved_AndARealChangeIsStillRefused() {
			//The stand-in's rows stay as they were, so after the payment the window asks whether all are to be marked received. Its box has no X, as every one with Yes and No.
			bool PressNo(Form form) {
				IEnumerable<Control> ListAll(Control control) => control.Controls.Cast<Control>().SelectMany(x => ListAll(x).Prepend(x));
				List<Control> listControls=ListAll(form).ToList();
				System.Windows.Forms.Button? button=listControls.OfType<System.Windows.Forms.Button>().FirstOrDefault(x => x.Text.Replace("&","")=="No");
				if(button==null || !listControls.Any(x => x.Text.Contains("mark them all as received",StringComparison.Ordinal))) {
					return false;
				}
				form.BeginInvoke(new Action(() => button.PerformClick()));
				return true;
			}
			foreach(bool isChanged in new[] { false,true }) {
				List<string> listMessages=WindowRig.Run(() => {
					using ClaimRig claimRig=new ClaimRig(isApi:true);
					FakeClaimsApi fakeClaimsApi=claimRig.Kit!.Server.Claims=new FakeClaimsApi();
					fakeClaimsApi.AnswerProblem("saveClaimEdit",503,"","Not now.");
					fakeClaimsApi.AnswerJson("receiveClaimPayment",new OpenPmsDentalBusiness.Api.Claim { ClaimNum=_claimEditDb.ClaimNumSent });
					ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
					Func<ApiArea,bool>? funcIsRoutedBefore=ApiRouting.FuncIsRoutedOverride;
					try {
						claimRig.Show(_claimEditDb.ClaimNumSent);
						ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
						object Invoke(string method,params object?[] arrayArgs) {
							MethodInfo methodInfo=typeof(FormClaimEdit).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!;
							return methodInfo.Invoke(claimRig.Window,arrayArgs)??"";
						}
						ClaimEditFacts claimEditFacts=claimRig.FactsOf(_claimEditDb.ClaimNumSent);
						Claim claim=claimEditFacts.Claim.Copy();
						ClaimRowsKnown claimRowsKnown=WindowRig.Get<ClaimRowsKnown>(claimRig.Window,"_claimRowsKnown");
						bool isSaved=(bool)Invoke("OwnRowsWrite",(Func<bool>)(() => {
							ClaimReads.Read(_claimEditDb.ClaimNumSent);//as before every save
							claimRig.Practice!.IsDown=true;
							return ClaimsEditRouted.SaveClaim(claim,null,null,null,null,x => null,out _,out _,claimSeen:new ClaimSeen(claim),claimRowsKnown:claimRowsKnown);
						}),null);
						claimRig.Practice!.IsDown=false;
						Assert.IsFalse(isSaved);
						ClaimProc claimProc=WindowRig.Get<List<ClaimProc>>(claimRig.Window,"_listClaimProcsForClaim").First(x => x.Status==ClaimProcStatus.NotReceived);
						Assert.IsTrue(claimProc.SecDateTEdit.Year<1880,"The rows on the screen have no times now.");
						Invoke("PayInPlace_StageReceiving");
						Invoke("PayInPlace_RefreshRowTexts",-1,-1);
						ClaimProc claimProcStored=claimEditFacts.ClaimProcs.First(x => x.ClaimProcNum==claimProc.ClaimProcNum);
						if(isChanged) {
							claimProcStored.SecDateTEdit=claimProcStored.SecDateTEdit.AddMinutes(1);
						}
						bool isPaid=(bool)Invoke("PayInPlace_Save");
						Assert.AreEqual(!isChanged,isPaid);
						List<FakeClaimsApi.Call> listCalls=fakeClaimsApi.Calls.FindAll(x => x.OperationId=="receiveClaimPayment");
						Assert.AreEqual(isChanged ? 0 : 1,listCalls.Count);
						if(!isChanged) {
							DateTimeOffset dateTimeOffset=listCalls[0].BodyJson!["Procedures"]!.AsArray().First(x => x!["ClaimProcNum"]!.GetValue<long>()==claimProc.ClaimProcNum)!["SecDateTEdit"]!.GetValue<DateTimeOffset>();
							Assert.AreEqual(claimProcStored.SecDateTEdit,PracticeClock.FromApi(dateTimeOffset),"For the API to compare once more.");
						}
					}
					finally {
						ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
						ApiClaims.FuncGetSessionOverride=null;
					}
				},PressNo);
				Assert.AreEqual(isChanged,listMessages.Any(x => x.Contains("Another user changed this claim's procedures",StringComparison.Ordinal)),string.Join(" | ",listMessages));
			}
		}

		///<summary>Split Claim takes the selected rows off the claim, and a payment that was typed in one of them would be gone.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ASplit_OfARowWithATypedPayment_IsNotMade() {
			List<string> listMessages=WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				claimRig.Show(_claimEditDb.ClaimNumSent);
				typeof(FormClaimEdit).GetMethod("PayInPlace_StageReceiving",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(claimRig.Window,null);
				OpenPmsDental.UI.GridOD gridProc=WindowRig.Get<OpenPmsDental.UI.GridOD>(claimRig.Window,"gridProc");
				Dictionary<long,ClaimProc> dictStaged=WindowRig.Get<Dictionary<long,ClaimProc>>(claimRig.Window,"_dictPayStaged");
				int countTyped=dictStaged.Count;
				Assert.IsTrue(countTyped>0);
				gridProc.SetAll(false);
				gridProc.SetSelected(gridProc.ListGridRows.FindIndex(x => x.Tag is ClaimProc claimProc && dictStaged.ContainsKey(claimProc.ClaimProcNum)),true);
				claimRig.TakeCalls();
				WindowRig.Call(claimRig.Window,"butSplit_Click");
				Assert.IsFalse(claimRig.TakeCalls().Any(x => !x.StartsWith("GET ",StringComparison.Ordinal)),"Nothing is saved or split.");
				Assert.AreEqual(countTyped,dictStaged.Count,"What was typed is there.");
			});
			Assert.IsTrue(listMessages.Any(x => x.Contains("typed and is not saved yet",StringComparison.Ordinal)),string.Join(" | ",listMessages));
		}

		///<summary>The payment is saved, and then the claims of the next insurance cannot be read to be printed: that is said, and not thrown to the save, which would call it a refusal.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheNextInsurancesClaims_ThatCannotBePrintedNow_AreSaid() {
			List<string> listMessages=WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				claimRig.Practice!.IsDown=true;
				ClaimL.CarryOutNextInsurance(new List<long> { _claimEditDb.ClaimNumSecond },ClaimL.PrintClaimsChosenByQuestion);
			});
			Assert.IsTrue(listMessages.Any(x => x.Contains("What you entered is saved",StringComparison.Ordinal)),string.Join(" | ",listMessages));
		}

		///<summary>CLICKS: Save of a claim that waits to be sent brings its row and what the check found. Nothing else is waited for, neither the claim again nor the clearinghouses: every read is held back here, and the window
		///closes all the same. What is missing is asked about as before.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void SaveOfAClaimThatWaits_WaitsForNothingButTheSave() {
			bool isWaitedFor=false;
			bool isClosed=false;
			string screens="";
			string asked="";
			List<string> listMessages=WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				claimRig.FactsOf(_claimEditDb.ClaimNumSent).Claim.ClaimStatus="W";
				claimRig.FactsOf(_claimEditDb.ClaimNumSent).ClaimProcs.ForEach(x => x.Status=ClaimProcStatus.NotReceived);//else Save asks about them first
				claimRig.Kit!.Server.Claims=new FakeClaimsApi();
				claimRig.Kit.Server.Claims.Answer("saveClaimEdit",call => FakeClaimsApi.Json(200,new OpenPmsDentalBusiness.Api.Claim { ClaimNum=_claimEditDb.ClaimNumSent }));
				ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
				Func<ApiArea,bool>? funcIsRoutedBefore=ApiRouting.FuncIsRoutedOverride;
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;//its saves too
				ApiClaims.FuncIsSendingTheApisOverride=() => true;
				ApiClaims.FuncIsToSendValidationServedOverride=() => true;
				try {
					claimRig.Show(_claimEditDb.ClaimNumSent);
					claimRig.Kit.Server.FuncScreen=(header,recordedRequest,answer) => {
						screens+=header.Split('?')[0]+" ";
						return new JsonObject { ["Operation"]="getClaimsToSend",["Result"]="There",["AsOf"]="s1.500",["Body"]=new JsonObject { ["Items"]=new JsonArray(ScreenPractice.ToNode(
							new OpenPmsDentalBusiness.Api.ClaimToSend { ClaimNum=_claimEditDb.ClaimNumSent,ClaimStatus="W",MedType="Dental",NoSendElect="SendElect",CanSendElect=true,Ordinal=1,
								ClearinghouseNum=claimRig.FactsOf(_claimEditDb.ClaimNumSent).HqClearinghouseNum,ClinicNum=claimRig.FactsOf(_claimEditDb.ClaimNumSent).Claim.ClinicNum,
								Validation=new OpenPmsDentalBusiness.Api.ClaimValidation { ClaimNum=_claimEditDb.ClaimNumSent,CanSend=true } })) } }.ToJsonString();
					};
					claimRig.TakeCalls();
					using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
					claimRig.Practice!.HoldReads=manualResetEventSlim;
					bool isReleased=false;
					using System.Threading.Timer timer=new System.Threading.Timer(_ => {
						isReleased=true;
						manualResetEventSlim.Set();
					},null,10000,Timeout.Infinite);
					WindowRig.Call(claimRig.Window,"butSave_Click");
					isWaitedFor=Volatile.Read(ref isReleased);
					asked=string.Join(", ",claimRig.TakeCalls());
					manualResetEventSlim.Set();
					claimRig.Practice.HoldReads=null;
					isClosed=!claimRig.Window.Visible;
				}
				finally {
					ApiClaims.FuncGetSessionOverride=null;
					ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
					ApiClaims.FuncIsSendingTheApisOverride=null;
					ApiClaims.FuncIsToSendValidationServedOverride=null;
				}
			});
			Assert.AreEqual("",string.Join(" | ",listMessages),"Asked: "+asked);
			Assert.AreEqual("getClaimsToSend ",screens);
			Assert.IsFalse(isWaitedFor,"The window waited for a read. Asked: "+asked);
			Assert.IsTrue(isClosed);
			Assert.IsTrue(asked.Split(", ").Count(x => x.StartsWith(CallOf(_claimEditDb.ClaimNumSent),StringComparison.Ordinal))<=1,"The claim once at most, behind the window. Asked: "+asked);
			Assert.IsFalse(asked.Contains("learinghouse",StringComparison.Ordinal),asked);
		}

		///<summary>An import stores the payer's claim number while the window is open and shows none. Save goes with the claim as it was shown, is refused by its version, reads the claim once, and keeps the number.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void SaveAfterAnImportStoredThePayersNumber_KeepsIt_ThoughTheWindowDidNotReadFirst() {
			const string NUMBER="SYN26123400001X";
			string asked="";
			List<string> listSaves=new List<string>();
			List<string> listMessages=WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				ClaimEditFacts claimEditFacts=claimRig.FactsOf(_claimEditDb.ClaimNumSent);
				claimEditFacts.Claim.OrigRefNum="";
				claimEditFacts.ClaimProcs.ForEach(x => x.Status=ClaimProcStatus.NotReceived);
				claimRig.Kit!.Server.Claims=new FakeClaimsApi();
				claimRig.Kit.Server.Claims.Answer("saveClaimEdit",call => {
					listSaves.Add(call.IfMatch+" "+call.Body);
					return call.IfMatch==claimEditFacts.ETag ? FakeClaimsApi.Json(200,new OpenPmsDentalBusiness.Api.Claim { ClaimNum=_claimEditDb.ClaimNumSent })
						: FakeClaimsApi.Problem(412,"precondition_failed","The claim was changed",null,null,null);
				});
				ApiClaims.FuncGetSessionOverride=OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride;
				Func<ApiArea,bool>? funcIsRoutedBefore=ApiRouting.FuncIsRoutedOverride;
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
				try {
					claimRig.Show(_claimEditDb.ClaimNumSent);
					claimEditFacts.Claim=claimEditFacts.Claim.Copy();
					claimEditFacts.Claim.OrigRefNum=NUMBER;//and nobody tells the window
					claimEditFacts.ETag="\"imported\"";
					claimRig.TakeCalls();
					WindowRig.Call(claimRig.Window,"butSave_Click");
					asked=string.Join(", ",claimRig.TakeCalls());
				}
				finally {
					ApiClaims.FuncGetSessionOverride=null;
					ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
				}
			});
			Assert.AreEqual("",string.Join(" | ",listMessages),"Asked: "+asked);
			Assert.AreEqual(2,listSaves.Count,"Refused, and sent again. "+string.Join(" / ",listSaves));
			Assert.IsFalse(listSaves[0].Contains(NUMBER,StringComparison.Ordinal),"The window did not know it.");
			StringAssert.StartsWith(listSaves[1],"\"imported\"");
			StringAssert.Contains(listSaves[1],NUMBER);
		}

		///<summary>CLICKS: Save closes the window. The claim before it is the one shown, with its version; nothing is asked until a save goes out.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void SaveOfTheWindow_TakesTheClaimAsShown_AndAsksNothingBeforeIt() {
			WindowRig.Run(() => {
				using ClaimRig claimRig=new ClaimRig(isApi:true);
				claimRig.Show(_claimEditDb.ClaimNumSent);
				claimRig.TakeCalls();
				using(claimRig.Screen.BeginSaves(isAsShown:true)) {
					ClaimEditData claimEditData=ClaimReads.Read(_claimEditDb.ClaimNumSent)!;
					Assert.AreSame(claimRig.Screen.Shown,claimEditData);
					Assert.AreNotEqual("",claimEditData.ETag);
					Assert.AreEqual(0,claimRig.TakeCalls().Count);
				}
				ClaimReads.Read(_claimEditDb.ClaimNumSent);
				Assert.AreEqual(1,claimRig.TakeCalls().Count,"Nothing is kept beyond the save.");
			});
		}
		#endregion After a save
	}
}
