// A dictated exam added to the chart (SCRIBE-2; docs/port-notes/SCRIBE-2.md), on the scratch database (Fb2Db): the rows it writes are compared with the rows the Chart
// module's own buttons write for the same thing, the module filled and never shown; one that fails leaves the others saved; and the practice's choices of codes are kept in
// the program's settings table. Synthetic patients, made-up procedure codes and phrases only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Charting;
using OpenPmsDentalBusiness.Speech.Readers;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class DictatedExamDbTests {
		internal const string CODE_CROWN="Z8101";
		private const string CODE_ROOT_CANAL="Z8102";
		private const string CODE_FILLING_ONE="Z8103";
		internal const string CODE_FILLING_TWO="Z8104";
		private const string CODE_DENTURE="Z8105";
		private const string CODE_FINDING="Z8106";
		private const string CODE_NIGHT_GUARD="Z8107";
		internal const string CODE_IMPLANT="Z8108";
		private const string CODE_VENEER="Z8109";
		private const ToothNumberingNomenclature UNIVERSAL=ToothNumberingNomenclature.Universal;
		///<summary>What differs between two entries of the same thing: their keys, the patient, the time, and the provider, who is compared on his own.</summary>
		internal static readonly string[] _arrayColumnsOwn={ "ProcNum","PatNum","DateTStamp","SecDateEntry","ProvNum" };
		private static bool _isSetUp;

		[TestInitialize]
		public void TestInitialize() {
			SetUp();
		}

		///<summary>Also for the tests of the tab (ObservationsTabTests).</summary>
		internal static void SetUp() {
			Fb2Db.Begin();
			if(_isSetUp) {
				return;
			}
			ProcedureCodeT.CreateProcCode(CODE_CROWN,treatmentArea:TreatmentArea.Tooth);
			ProcedureCodeT.CreateProcCode(CODE_ROOT_CANAL,treatmentArea:TreatmentArea.Tooth);
			ProcedureCodeT.CreateProcCode(CODE_FILLING_ONE,treatmentArea:TreatmentArea.Surf);
			ProcedureCodeT.CreateProcCode(CODE_FILLING_TWO,treatmentArea:TreatmentArea.Surf);
			ProcedureCodeT.CreateProcCode(CODE_DENTURE,treatmentArea:TreatmentArea.Arch);
			ProcedureCodeT.CreateProcCode(CODE_FINDING,treatmentArea:TreatmentArea.Tooth);
			ProcedureCodeT.CreateProcCode(CODE_NIGHT_GUARD,treatmentArea:TreatmentArea.Mouth);
			ProcedureCodeT.CreateProcCode(CODE_IMPLANT,treatmentArea:TreatmentArea.Tooth);
			ProcedureCodeT.CreateProcCode(CODE_VENEER,treatmentArea:TreatmentArea.Tooth);
			//The practice's AutoCodes of the scratch database's seed are of other codes: hidden, so that only these decide.
			Fb2Db.Execute("UPDATE autocode SET IsHidden=1");
			Fb2Db.Execute("DELETE FROM procbuttonquick");
			Fb2Db.Execute("DELETE FROM procbuttonitem");
			AutoCode autoCode=AutoCodeT.CreateAutoCode("Amalgam");
			AddAutoCodeItem(autoCode,CODE_FILLING_ONE,AutoCondition.One_Surf);
			AddAutoCodeItem(autoCode,CODE_FILLING_TWO,AutoCondition.Two_Surf);
			AddQuick("Crown",CODE_CROWN);
			AddQuick("Root canal",CODE_ROOT_CANAL);
			AddQuick("Night guard",CODE_NIGHT_GUARD);
			AddQuick("Implant",CODE_IMPLANT);
			Cache.Refresh(InvalidType.AllLocal);
			_isSetUp=true;
		}

		private static void AddAutoCodeItem(AutoCode autoCode,string procCode,AutoCondition autoCondition) {
			AutoCodeItem autoCodeItem=AutoCodeItemT.CreateAutoCodeItem(autoCode.AutoCodeNum,CodeNum(procCode));
			AutoCodeConds.Insert(new AutoCodeCond { AutoCodeItemNum=autoCodeItem.AutoCodeItemNum,Cond=autoCondition });
		}

		private static void AddQuick(string description,string procCode) {
			ProcButtonQuicks.Insert(new ProcButtonQuick { Description=description,CodeValue=procCode,Surf="" });
		}

		private static long CodeNum(string procCode) {
			return ProcedureCodes.GetCodeNum(procCode);
		}

		internal static long NewPatient(long provNum) {
			return PatientT.CreatePatient(lName:"Synthetic",fName:"Exam",priProvNum:provNum,birthDate:new DateTime(1980,1,1)).PatNum;
		}

		private static ObservationItems Dictate(long patNum,string text,string findingCode="",WorkCodeChoices? workCodeChoices=null) {
			ObservationItems observationItems=new ObservationItems(patNum,new ConditionCodes(PracticeCodes.Load(),workCodeChoices??new WorkCodeChoices(),findingCode),ChartFacts.Load(patNum));
			ConditionsReader reader=new ConditionsReader(UNIVERSAL);
			foreach(string phrase in text.Split('|')) {
				observationItems.Apply(reader.Read(phrase));
			}
			observationItems.Apply(reader.Finish());
			return observationItems;
		}

		private static ObservationSaveResult Save(ObservationItems observationItems,long provNum) {
			return new ObservationSaver(provNum,DateTime.Today,UNIVERSAL).Save(observationItems);
		}

		#region Beside the Chart's buttons
		///<summary>A window of the program for the module to be in, never shown.</summary>
		private sealed class HostForm:FormODBase {
			public HostForm() {
				ClientSize=new System.Drawing.Size(1420,840);
				InitializeLayoutManager();
			}
		}

		private static IEnumerable<Control> GetAll(Control control) {
			return control.Controls.Cast<Control>().SelectMany(x => GetAll(x).Prepend(x));
		}

		internal static T GetField<T>(ControlChart controlChart,string name) {
			return (T)typeof(ControlChart).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(controlChart)!;
		}

		internal static void Call(ControlChart controlChart,string method,params object?[] arrayArgs) {
			try {
				typeof(ControlChart).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(controlChart,arrayArgs);
			}
			catch(TargetInvocationException ex) when(ex.InnerException!=null) {
				System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
			}
		}

		///<summary>The Chart module of the patient, filled as the program fills it.</summary>
		internal static void RunChart(long patNum,Action<ControlChart> action) {
			FormOpenDental formOpenDental=(FormOpenDental)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(FormOpenDental));
			FieldInfo fieldInfoSingleton=typeof(FormOpenDental).GetField("_formOpenDentalSingleton",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public)!;
			object? formOpenDentalBefore=fieldInfoSingleton.GetValue(null);
			typeof(FormOpenDental).GetField("splitContainer",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(formOpenDental,
				new OpenPmsDental.UI.SplitContainer { Panel2Collapsed=true });
			fieldInfoSingleton.SetValue(null,formOpenDental);//the Chart asks the main window for its layout
			try {
				using HostForm form=new HostForm();
				LayoutManagerForms layoutManager=form.GetLayoutManager();
				if(form.PanelClient==null || form.PanelBorders==null) {
					layoutManager.SetPanelClient(form);
				}
				using ControlChart controlChart=new ControlChart { Bounds=new System.Drawing.Rectangle(0,0,1400,800),Pd=new PatientData() };
				layoutManager.Add(controlChart,form.PanelClient);
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				foreach(Control control in GetAll(form)) {
					Assert.AreNotEqual(IntPtr.Zero,control.Handle);
				}
				controlChart.InitializeOnStartup();
				controlChart.ModuleSelected(patNum);
				action(controlChart);
			}
			finally {
				fieldInfoSingleton.SetValue(null,formOpenDentalBefore);
			}
		}

		///<summary>Presses the quick button of the code with the status, the teeth and the surfaces chosen.</summary>
		internal static void Press(ControlChart controlChart,string procCode,ProcStat procStat,string surfaces,params string[] arrayTeeth) {
			typeof(ControlChart).GetField("_procStatNew",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(controlChart,procStat);
			Select(controlChart,arrayTeeth);
			GetField<Control>(controlChart,"textSurf").Text=surfaces;
			Call(controlChart,"ProcButtonClicked",null,new ProcButtonQuick { CodeValue=procCode,Surf=surfaces });
		}

		internal static void Select(ControlChart controlChart,params string[] arrayTeeth) {
			ToothChartRelay toothChartRelay=GetField<ToothChartRelay>(controlChart,"_toothChartRelay");
			foreach(string toothNum in toothChartRelay.SelectedTeeth.ToList()) {
				toothChartRelay.SetSelected(toothNum,false);
			}
			foreach(string toothNum in arrayTeeth) {
				toothChartRelay.SetSelected(toothNum,true);
			}
			CollectionAssert.AreEquivalent(arrayTeeth,toothChartRelay.SelectedTeeth.ToArray());
		}

		internal static List<Dictionary<string,string>> GetRows(string table,long patNum,params string[] arrayColumnsOwn) {
			DataTable dataTable=DataCore.GetTable("SELECT * FROM "+table+" WHERE PatNum="+POut.Long(patNum));
			return dataTable.Rows.Cast<DataRow>().Select(x => dataTable.Columns.Cast<DataColumn>().Where(y => !arrayColumnsOwn.Contains(y.ColumnName))
				.ToDictionary(y => y.ColumnName,y => x[y].ToString()!)).ToList();
		}

		internal static string Key(Dictionary<string,string> dictRow) {
			return string.Join("|",dictRow.OrderBy(x => x.Key,StringComparer.Ordinal).Select(x => x.Key+"="+x.Value));
		}

		///<summary>The same exam on two patients, one by the Chart's buttons and one dictated: the same rows.</summary>
		[TestMethod]
		public void TheRowsAreTheChartsOwn() {
			StaRunner.Run(() => {
				Fb2Db.Begin();//the culture and the connection of this thread
				long provNum=ProviderT.CreateProvider("SCR1");
				long patNumButtons=NewPatient(provNum);
				long patNumDictated=NewPatient(provNum);
				RunChart(patNumButtons,controlChart => {
					Select(controlChart,"1","16","19");
					Call(controlChart,"butMissing_Click",controlChart,EventArgs.Empty);
					Press(controlChart,CODE_CROWN,ProcStat.EO,"","14","30");
					Press(controlChart,CODE_ROOT_CANAL,ProcStat.EC,"","30");
					Press(controlChart,CODE_FILLING_TWO,ProcStat.EO,"MO","3");
					Press(controlChart,CODE_FILLING_ONE,ProcStat.EO,"F","8");
					Press(controlChart,CODE_IMPLANT,ProcStat.EO,"","19");
					Press(controlChart,CODE_NIGHT_GUARD,ProcStat.EO,"");
					Press(controlChart,CODE_FINDING,ProcStat.Cn,"","18");
				});
				ObservationItems observationItems=Dictate(patNumDictated,"Missing 1, 16 and 19.|Crowns on 14 and 30.|Root canal on 30, done here.|MO amalgam on 3.|Buccal amalgam on 8.|"
					+"Implant at 19.|The patient has an upper night guard.|Watch 18 occlusal.",findingCode:CODE_FINDING);
				Assert.AreEqual("",string.Join("/",observationItems.ListItems.Where(x => !x.IsTicked).Select(x => x.Id+" "+x.Marks)));
				ObservationSaveResult result=Save(observationItems,provNum);
				Assert.AreEqual("",result.Error);
				Assert.AreEqual(0,result.CountFailed,string.Join("/",observationItems.ListItems.Select(x => x.SaveError)));
				Assert.AreEqual(11,result.CountSaved);
				Assert.IsFalse(observationItems.HasPending);

				List<string> listButtons=GetRows("procedurelog",patNumButtons,_arrayColumnsOwn).ConvertAll(x => Key(x));
				List<string> listDictated=GetRows("procedurelog",patNumDictated,_arrayColumnsOwn).ConvertAll(x => Key(x));
				Assert.AreEqual(8,listButtons.Count);
				listButtons.Sort(StringComparer.Ordinal);
				listDictated.Sort(StringComparer.Ordinal);
				Assert.AreEqual(string.Join("\n",listButtons),string.Join("\n",listDictated));

				listButtons=GetRows("toothinitial",patNumButtons,"ToothInitialNum","PatNum","SecDateTEntry","SecDateTEdit").ConvertAll(x => Key(x));
				listDictated=GetRows("toothinitial",patNumDictated,"ToothInitialNum","PatNum","SecDateTEntry","SecDateTEdit").ConvertAll(x => Key(x));
				Assert.AreEqual(3,listButtons.Count);
				CollectionAssert.AreEquivalent(listButtons,listDictated);
				Assert.AreEqual(GetRows("recall",patNumButtons).Count,GetRows("recall",patNumDictated).Count);
				Assert.AreEqual(GetRows("claimproc",patNumButtons).Count,GetRows("claimproc",patNumDictated).Count);
				Assert.AreEqual(Fb2Db.Scalar("SELECT DateFirstVisit FROM patient WHERE PatNum="+patNumButtons),Fb2Db.Scalar("SELECT DateFirstVisit FROM patient WHERE PatNum="+patNumDictated));
				//The one difference: a finding has its words as its note.
				Assert.AreEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM procnote WHERE PatNum="+patNumButtons));
				Assert.AreEqual("Watch 18 occlusal",Fb2Db.Scalar("SELECT Note FROM procnote WHERE PatNum="+patNumDictated));
				CollectionAssert.AreEqual(new[] { "#18 O: Watch 18 occlusal" },result.ListNoteLines.ToArray());
			});
		}
		#endregion Beside the Chart's buttons

		[TestMethod]
		public void TheProviderIsTheOneSpeaking_AndStatusesAndDatesAreTheCharts() {
			long provNumPatient=ProviderT.CreateProvider("SCR2");
			long provNumSpeaking=ProviderT.CreateProvider("SCR3");
			long patNum=NewPatient(provNumPatient);
			ObservationItems observationItems=Dictate(patNum,"Crown on 14.|Crown on 15, done here.|Caries on 3 mesial.",findingCode:CODE_FINDING);
			ObservationSaveResult result=new ObservationSaver(provNumSpeaking,new DateTime(2026,12,1),UNIVERSAL).Save(observationItems);
			Assert.AreEqual(3,result.CountSaved);
			List<Procedure> listProcedures=result.ListProcNums.Select(x => Procedures.GetOneProc(x,true)).ToList();
			Assert.IsTrue(listProcedures.TrueForAll(x => x.ProvNum==provNumSpeaking && x.DateTP==new DateTime(2026,12,1) && x.Priority==0));
			CollectionAssert.AreEqual(new[] { ProcStat.EO,ProcStat.EC,ProcStat.Cn },listProcedures.ConvertAll(x => x.ProcStatus));
			Assert.AreEqual(DateTime.MinValue,listProcedures[0].ProcDate,"When work done elsewhere was done is not known.");
			Assert.AreEqual(new DateTime(2026,12,1),listProcedures[1].ProcDate);
			Assert.AreEqual(0d,listProcedures[0].ProcFee);
			Assert.AreEqual("Caries on 3 mesial",listProcedures[2].Note);
			Assert.AreEqual(Security.CurUser.UserNum,listProcedures[2].UserNum);
			CollectionAssert.AreEqual(new[] { "#3 M: Caries on 3 mesial" },result.ListNoteLines.ToArray());
			List<string> listLogTexts=Fb2Db.GetLogTexts(EnumPermType.ProcEdit,"#").FindAll(x => x.EndsWith("entered from dictation.",StringComparison.Ordinal));
			CollectionAssert.IsSubsetOf(new[] { "#14, "+CODE_CROWN+", EO, entered from dictation.","#15, "+CODE_CROWN+", EC, entered from dictation.",
				"#3 M, "+CODE_FINDING+", Cn, entered from dictation." },listLogTexts);
			Assert.IsFalse(listLogTexts.Exists(x => x.Contains("aries",StringComparison.Ordinal)),"No words said in the log");
		}

		[TestMethod]
		public void WithoutACodeForFindings_OnlyTheLine() {
			long provNum=ProviderT.CreateProvider("SCR4");
			long patNum=NewPatient(provNum);
			ObservationSaveResult result=Save(Dictate(patNum,"Watch 19, incipient caries on the occlusal."),provNum);
			Assert.AreEqual(1,result.CountSaved);
			Assert.AreEqual(0,result.ListProcNums.Count);
			CollectionAssert.AreEqual(new[] { "#19 O: Watch 19, incipient caries on the occlusal" },result.ListNoteLines.ToArray());
			Assert.AreEqual("0",Fb2Db.Scalar("SELECT COUNT(*) FROM procedurelog WHERE PatNum="+patNum));
		}

		///<summary>One that cannot be saved stays with its reason, and the others are on the chart; what is not ticked is not touched.</summary>
		[TestMethod]
		public void OneFails_TheOthersAreSaved() {
			long provNum=ProviderT.CreateProvider("SCR5");
			long patNum=NewPatient(provNum);
			ObservationItems observationItems=Dictate(patNum,"Crown on 14.|Upper denture.|Crown on 15.|Veneer on 8.");
			observationItems.SetCode(2,CodeNum(CODE_DENTURE));
			Assert.AreEqual(ObservationMark.NoCode,observationItems.ListItems[3].Marks);
			//Its category is hidden once the list was made.
			Def def=DefT.CreateDefinition(DefCat.ProcCodeCats,"Hidden for SCRIBE-2",isHidden:true);
			long procCatBefore=ProcedureCodes.GetProcCode(CODE_DENTURE).ProcCat;
			Fb2Db.Execute("UPDATE procedurecode SET ProcCat="+def.DefNum+" WHERE ProcCode='"+CODE_DENTURE+"'");
			Cache.Refresh(InvalidType.ProcCodes,InvalidType.Defs);
			try {
				ObservationSaveResult result=Save(observationItems,provNum);
				Assert.AreEqual(2,result.CountSaved);
				Assert.AreEqual(1,result.CountFailed);
				Assert.AreEqual("The code is in a hidden category.",observationItems.ListItems[0].SaveError);
				Assert.IsFalse(observationItems.ListItems[0].IsTicked);
				Assert.AreEqual(2,observationItems.ListItems.Count,"The denture and the veneer without a code");
				Assert.AreEqual("14,15",Fb2Db.Scalar("SELECT GROUP_CONCAT(ToothNum ORDER BY ProcNum) FROM procedurelog WHERE PatNum="+patNum));
				Assert.AreEqual(0,Save(observationItems,provNum).CountSaved,"Nothing is ticked.");
			}
			finally {
				Fb2Db.Execute("UPDATE procedurecode SET ProcCat="+procCatBefore+" WHERE ProcCode='"+CODE_DENTURE+"'");
				Cache.Refresh(InvalidType.ProcCodes);
			}
		}

		///<summary>The same crown was charted on another computer while the list was open.</summary>
		[TestMethod]
		public void TheChartChangedMeanwhile_TheLineIsNotAdded() {
			long provNum=ProviderT.CreateProvider("SCR6");
			long patNum=NewPatient(provNum);
			ObservationItems observationItems=Dictate(patNum,"Crown on 14.|Crown on 15.|missing 1");
			Assert.AreEqual(1,Save(Dictate(patNum,"Crown on 14."),provNum).CountSaved);
			ObservationSaveResult result=Save(observationItems,provNum);
			Assert.AreEqual(2,result.CountSaved);
			Assert.AreEqual(1,result.CountFailed);
			Assert.AreEqual(ObservationMark.AlreadyOnChart|ObservationMark.SaveFailed,observationItems.ListItems[0].Marks);
			observationItems.SetTicked(1,true);
			Assert.AreEqual(1,Save(observationItems,provNum).CountSaved,"The user has seen it and wants it.");
			CollectionAssert.AreEqual(new[] { "1" },result.ListTeeth.ToArray());
		}

		[TestMethod]
		public void WithoutAProvider_NothingIsTried() {
			ObservationItems observationItems=Dictate(NewPatient(ProviderT.CreateProvider("SCR7")),"missing 1");
			Assert.AreNotEqual("",Save(observationItems,0).Error);
			Assert.AreNotEqual("",Save(observationItems,ProviderT.CreateProvider("SCR8",isHidden:true)).Error);
			Assert.AreEqual(1,observationItems.ListItems.Count);
		}

		[TestMethod]
		public void AnUndoAfterSavingIsReported() {
			long provNum=ProviderT.CreateProvider("SCR9");
			long patNum=NewPatient(provNum);
			ConditionsReader reader=new ConditionsReader(UNIVERSAL);
			ObservationItems observationItems=new ObservationItems(patNum,ConditionCodes.Load(),ChartFacts.Load(patNum));
			observationItems.Apply(reader.Read("missing 1"));
			Save(observationItems,provNum);
			observationItems.Apply(reader.Read("undo"));
			Assert.AreEqual(1,observationItems.ListChangedAfterSaving.Count);
			Assert.AreEqual("1",Fb2Db.Scalar("SELECT COUNT(*) FROM toothinitial WHERE PatNum="+patNum));
		}

		[TestMethod]
		public void RememberKeepsThePracticesChoice() {
			long provNum=ProviderT.CreateProvider("SCR0");
			long patNum=NewPatient(provNum);
			try {
				ObservationItems observationItems=new ObservationItems(patNum,ConditionCodes.Load(),ChartFacts.Load(patNum));
				ConditionsReader reader=new ConditionsReader(UNIVERSAL);
				observationItems.Apply(reader.Read("Veneers on 8 and 9."));
				observationItems.SetCode(1,CodeNum(CODE_VENEER),isRemembered:true);
				Assert.AreEqual(CodeNum(CODE_VENEER),observationItems.ListItems[1].CodeNum,"For the other one at once");
				Assert.AreEqual(WorkCodeSource.SavedChoice,observationItems.ListItems[1].CodeSource);
				Assert.AreEqual("Veneer||||="+CODE_VENEER,Fb2Db.Scalar("SELECT SettingValue FROM forksetting WHERE SettingKey='"+WorkCodeChoices.KEY_CODES+"'"));
				Assert.AreEqual(1,Fb2Db.GetLogTexts(EnumPermType.Setup,WorkCodeChoices.LOG_PREFIX).Count);
				Assert.AreEqual(CodeNum(CODE_VENEER),Dictate(patNum,"veneer on 7",workCodeChoices:WorkCodeChoices.Load()).ListItems[0].CodeNum);
				Assert.IsTrue(WorkCodeChoices.Save(WorkCodeChoices.Load(),CODE_FINDING));
				Assert.IsFalse(WorkCodeChoices.Save(WorkCodeChoices.Load(),CODE_FINDING),"Nothing changed.");
				Assert.AreEqual(CODE_FINDING,WorkCodeChoices.LoadFindingCode());
				//A user without Setup: the item has its code, the practice no new choice.
				Fb2Db.LogInWith();
				observationItems.Apply(reader.Read("Night guard."));
				Assert.ThrowsExactly<ApplicationException>(() => observationItems.SetCode(3,CodeNum(CODE_NIGHT_GUARD),isRemembered:true));
				Assert.AreEqual(CodeNum(CODE_NIGHT_GUARD),observationItems.ListItems[2].CodeNum);
				Assert.AreEqual(1,WorkCodeChoices.Load().ListChoices.Count);
			}
			finally {
				Fb2Db.Execute("DELETE FROM forksetting WHERE SettingKey IN ('"+WorkCodeChoices.KEY_CODES+"','"+WorkCodeChoices.KEY_FINDING_CODE+"')");
				Cache.Refresh(InvalidType.Prefs);
			}
		}
	}
}
