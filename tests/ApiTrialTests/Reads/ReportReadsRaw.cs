// READS-G10: the raw reports, those for public health and the files, the reports of accounting, those that other windows open, and the sources of the graphs (RD-8, docs/port-notes/READS-REPORTS.md, groups 3 to 5),
// read as ReportReads.cs reads the first three. A raw report is compared by the rows of its query window, readable and raw; the program's query has no order, so they are compared in one of their own.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using CodeBase;
using EhrLaboratories;
using OpenPmsDental;
using OpenPmsDental.ReportingComplex;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsDentalGraph.Cache;
using OpenPmsTestsShared;

namespace ApiTrialTests.Reads {
	public static partial class ReportReads {
		public const string SHARED_EMAIL="Report, Patients sharing an e-mail";
		///<summary>With a year of age 6 to 9 in it, which the dental sealant measure asks for.</summary>
		private const int YEAR_SEALANTS=2024;

		private static IEnumerable<ReadTrial> GetRaw() {
			yield return MakeRaw("Report, Raw Screening","ODRawScreeningData","RawScreeningData",nameof(FormRpPHRawScreen),GetScreenings);
			yield return MakeRaw("Report, Raw Population","ODRawPopulationData","RawPopulationData",nameof(FormRpPHRawPop),GetPopulation);
			yield return MakeRaw("Report, Patient Notes","ODPatientNotes","PatientNotes",nameof(FormSearchPatNotes),GetPatientNotes);
			yield return MakeRaw("Report, Patients - Raw","ODPatientsRaw","PatientsRaw",nameof(FormRpPatients),GetPatientsRaw);
			yield return MakeRaw("Report, Referrals - Raw","ODReferralsRaw","ReferralsRaw",nameof(FormRpReferrals),GetReferralsRaw);
			yield return MakeOther("Report, Recalls - Raw",EnumPermType.UserQuery,GetRecallsRaw);
			yield return MakeOther("Report, Confirmations - Raw",EnumPermType.UserQuery,GetConfirmationsRaw);
			yield return MakePage("Report, Dental Sealant Measure","ODDentalSealantMeasure","DentalSealantMeasure",nameof(FormRpDentalSealantMeasure),GetSealants);
			yield return MakePage("Report, UDS+",DisplayReports.ReportNames.UdsPlus,"UdsPlus",nameof(FormRpUdsPlus),GetUdsPlus,"butReport_Click");
			yield return MakeFile("Report, Eligibility File","ODEligibilityFile","EligibilityFile",nameof(FormRpArizonaPrimaryCareEligibility),"Eligibility");
			yield return MakeFile("Report, Encounter File","ODEncounterFile","EncounterFile",nameof(FormRpArizonaPrimaryCareEncounter),"Encounter");
			//No entry of the menu and no line of the Audit Trail, and the Chart's right alone opens it
			yield return new ReadTrial("Report, EHR Patient List") { Covers=new[] { "ReportRuns.Run" },Rights=new[] { EnumPermType.ChartModule },Cases=GetEhrPatientLists,
				Operations=new[] { ApiOperations.RunReport,ApiOperations.GetReportRun,ApiOperations.ListReportRunRows } };
			yield return MakeOther("Report, Balance Sheet",EnumPermType.Accounting,GetBalanceSheet);
			yield return MakeOther("Report, Profit and Loss",EnumPermType.Accounting,x => GetLedgers(x,"ProfitLoss",nameof(FormRpAccountingProfitLoss),() => new FormRpAccountingProfitLoss()));
			yield return MakeOther("Report, General Ledger",EnumPermType.Accounting,x => GetLedgers(x,"GeneralLedger",nameof(FormRpAccountingGenLedg),() => new FormRpAccountingGenLedg()));
			yield return MakeOther(SHARED_EMAIL,EnumPermType.Reports,GetSharedEmail);
			yield return MakeOwn("Report, Supply Usage",GetSupplyUsage,ApiOperations.GetSupplyUsageReport);
			yield return MakeOwn("Report, Laser Labels",GetLaserLabels,ApiOperations.ListPatientsForLabels);
			foreach(KeyValuePair<string,Func<object>> graph in _dictGraphs) {
				yield return MakeOther("Report, "+graph.Key,EnumPermType.GraphicalReports,x => GetGraph(x,graph.Key,graph.Value));
			}
		}

		#region The patient list of the EHR windows
		///<summary>Each kind of condition by what most rows have, with days and without, each kind of lab value, and several together.</summary>
		private static IEnumerable<ReadCase> GetEhrPatientLists(ReadData readData) {
			EhrPatListElement2014 MakeElement(EhrRestrictionType ehrRestrictionType,string compareString,EhrOperand ehrOperand=EhrOperand.Equals,int yearsBack=0) {
				return new EhrPatListElement2014 { Restriction=ehrRestrictionType,CompareString=compareString,Operand=ehrOperand,StartDate=yearsBack==0 ? DateTime.MinValue : readData.Now.Date.AddYears(-yearsBack),
					EndDate=yearsBack==0 ? DateTime.MinValue : readData.Now.Date };
			}
			ReadCase MakeList(string name,params EhrPatListElement2014[] arrayElements) {
				List<EhrPatListElement2014> listElements=arrayElements.ToList();
				return new ReadCase(name,() => ShowEhrPatients(EhrPatientList.FromDatabase(listElements),listElements),
					() => ShowEhrPatients(EhrPatientList.FromAnswer(new ReportRuns().Run(EhrPatientList.REPORT,EhrPatientList.MakeRequest(listElements)),listElements),listElements));
			}
			EhrPatListElement2014 old=MakeElement(EhrRestrictionType.Birthdate,"60",EhrOperand.GreaterThan);
			EhrPatListElement2014 gender=MakeElement(EhrRestrictionType.Gender,"");
			yield return MakeList("over 60",old);
			yield return MakeList("under 6",MakeElement(EhrRestrictionType.Birthdate,"6",EhrOperand.LessThan));
			yield return MakeList("of 40, with the gender",MakeElement(EhrRestrictionType.Birthdate,"40"),gender);
			foreach(ContactMethod contactMethod in new[] { ContactMethod.Email,ContactMethod.WirelessPh,ContactMethod.SeeNotes }) {
				yield return MakeList("over 60, "+contactMethod,old,MakeElement(EhrRestrictionType.CommPref,contactMethod.ToString()));
			}
			string problem=GetUsual("SELECT IF(SnomedCode!='',SnomedCode,ICD9Code) FROM diseasedef INNER JOIN disease ON disease.DiseaseDefNum=diseasedef.DiseaseDefNum WHERE SnomedCode!='' OR ICD9Code!='' GROUP BY 1 ORDER BY COUNT(*) DESC,1 LIMIT 1");
			string medication=GetUsual("SELECT MedName FROM medication INNER JOIN medicationpat ON medicationpat.MedicationNum=medication.MedicationNum WHERE MedName!='' GROUP BY MedName ORDER BY COUNT(*) DESC,MedName LIMIT 1");
			string allergy=GetUsual("SELECT Description FROM allergydef INNER JOIN allergy ON allergy.AllergyDefNum=allergydef.AllergyDefNum WHERE Description!='' GROUP BY Description ORDER BY COUNT(*) DESC,Description LIMIT 1");
			foreach((EhrRestrictionType ehrRestrictionType,string text) in new[] { (EhrRestrictionType.Problem,problem),(EhrRestrictionType.Medication,medication),(EhrRestrictionType.Allergy,allergy) }) {
				if(text=="") {
					continue;//the practice has none
				}
				yield return MakeList("the usual "+ehrRestrictionType,MakeElement(ehrRestrictionType,text));
				yield return MakeList("the usual "+ehrRestrictionType+" of two years, with age and gender",gender,MakeElement(ehrRestrictionType,text,yearsBack:2),MakeElement(EhrRestrictionType.Birthdate,"0",EhrOperand.GreaterThan));
			}
			if(medication!="" && allergy!="") {
				yield return MakeList("a medication and an allergy",MakeElement(EhrRestrictionType.Medication,medication.Substring(0,Math.Min(4,medication.Length))),MakeElement(EhrRestrictionType.Allergy,allergy),old);
			}
			yield return MakeList("a problem that nobody has",MakeElement(EhrRestrictionType.Problem,"NOCODE"));
			//The value that is compared with is one that a result has.
			foreach((HL70125 hL70125,string column,EhrOperand ehrOperand) in new[] { (HL70125.NM,"ObservationValueNumeric",EhrOperand.GreaterThan),(HL70125.CWE,"ObservationValueCodedElementID",EhrOperand.Equals),
				(HL70125.CE,"ObservationValueCodedElementID",EhrOperand.Equals),(HL70125.TS,"ObservationValueDateTime",EhrOperand.LessThan),(HL70125.DT,"DATE(RPAD(ObservationValueDateTime,8,'01'))",EhrOperand.LessThan),
				(HL70125.TM,"ObservationValueTime",EhrOperand.GreaterThan),(HL70125.SN,"''",EhrOperand.Equals),(HL70125.ST,"''",EhrOperand.Equals) })
			{
				string where=" FROM ehrlabresult WHERE ObservationIdentifierID!='' AND ValueType='"+hL70125+"'";
				string code=GetUsual("SELECT ObservationIdentifierID"+where+" GROUP BY 1 ORDER BY COUNT(*) DESC,1 LIMIT 1");
				if(code=="") {
					continue;
				}
				foreach(int yearsBack in new[] { 0,20 }) {
					EhrPatListElement2014 lab=MakeElement(EhrRestrictionType.LabResult,code,ehrOperand,yearsBack);
					lab.LabValueType=hL70125;
					lab.LabValue=GetUsual("SELECT CAST("+(ehrOperand==EhrOperand.LessThan ? "MAX" : "MIN")+"("+column+") AS CHAR)"+where+" AND ObservationIdentifierID='"+POut.String(code)+"'");
					yield return MakeList("a lab result, "+hL70125+(yearsBack==0 ? "" : ", of 20 years"),lab,gender);
				}
			}
		}

		///<summary>By patient, as the program's query has no order of its own and the service sorts by name. The birth date only for a user who may see it: the service leaves it out for the others.</summary>
		private static string ShowEhrPatients(EhrPatientList ehrPatientList,List<EhrPatListElement2014> listElements) {
			HashSet<int> hashSetBirthdates=new HashSet<int>();
			int place=3;
			foreach(EhrPatListElement2014 ehrPatListElement2014 in listElements) {
				if(ehrPatListElement2014.Restriction==EhrRestrictionType.Birthdate) {
					hashSetBirthdates.Add(place);
				}
				place+=ehrPatListElement2014.Restriction==EhrRestrictionType.Birthdate || ehrPatListElement2014.Restriction==EhrRestrictionType.LabResult ? 2 : 1;
			}
			bool isBirthdateSeen=Security.IsAuthorized(EnumPermType.PatientDOBView,true);
			string ToText(object value) => value is DateTime date ? (date.Year<1880 ? "" : date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)) : Convert.ToString(value,CultureInfo.InvariantCulture)??"";
			//The age of somebody whose birth date lies in the future has no meaning, and the two ways count it differently.
			string ToAge(string text) => long.TryParse(text,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out long age) && age<0 ? "not born" : text;
			return string.Join("\n",ehrPatientList.Table.Rows.Cast<DataRow>().Select(x => string.Join("|",x.ItemArray.Select((value,i) => hashSetBirthdates.Contains(i) && !isBirthdateSeen ? "" : hashSetBirthdates.Contains(i-1) ? ToAge(ToText(value!)) : ToText(value!))))
				.OrderBy(x => x,StringComparer.Ordinal));
		}
		#endregion The patient list of the EHR windows

		#region What a report is made of
		///<summary>A raw report of the menu, which asks for the permission to make queries.</summary>
		private static ReadTrial MakeRaw(string title,string internalName,string report,string window,Func<ReadData,IEnumerable<Choice>> funcChoices) {
			return Make(title,readData => funcChoices(readData).Select(x => {
				Func<object?> open=() => ShowWindows(new Dictionary<string,Action<Form,DataSet>> { [window]=(form,dataSet) => {
						x.Choose(form);
						WindowParts.Press(form,"butOK_Click");
					} },() => FormReportsMore.OpenReportHelper(DisplayReports.GetByInternalName(internalName)??throw new InvalidOperationException("The Reports menu has no "+internalName+"."),DateTime.Today));
				return new ReadCase(x.Name,open,Security.IsAuthorized(EnumPermType.UserQuery,true) && Security.IsAuthorized(EnumPermType.Reports,true) ? open
					: () => new ReportRuns().Run(report,x.ReportRunRequest));
			}),EnumPermType.UserQuery);
		}

		///<summary>A report that another window opens, by the permission of that window.</summary>
		private static ReadTrial MakeOther(string title,EnumPermType permType,Func<ReadData,IEnumerable<ReadCase>> funcCases) {
			return Make(title,funcCases,permType);
		}

		///<summary>By the operation that is its own.</summary>
		private static ReadTrial MakeOwn(string title,Func<ReadData,IEnumerable<ReadCase>> funcCases,ApiOperation apiOperation) {
			return new ReadTrial(title) { Covers=new[] { "ReportLists.Send" },Cases=funcCases,Operations=new[] { apiOperation } };
		}

		private static ReadTrial Make(string title,Func<ReadData,IEnumerable<ReadCase>> funcCases,EnumPermType permType) {
			ReadTrial readTrial=Make(title,funcCases);
			readTrial.Rights=new[] { permType };
			readTrial.Writes=new[] { EnumPermType.Reports,EnumPermType.UserQuery }.Append(permType).Distinct().ToArray();
			if(permType==EnumPermType.UserQuery) {
				readTrial.IsRawReport=true;
				readTrial.Cases=readData => {
					StoreFirstLook();
					return funcCases(readData);
				};
			}
			return readTrial;
		}

		///<summary>The question itself for a user whose window does not open.</summary>
		private static ReadCase MakeCaseOf(string name,EnumPermType permType,string report,ReportRunRequest reportRunRequest,Func<object?> open) {
			return new ReadCase(name,open,Security.IsAuthorized(permType,true) ? open : () => new ReportRuns().Run(report,reportRunRequest));
		}

		///<summary>What the windows show that open one from another: the query window's rows, a page, and what the actions take.</summary>
		private static DataSet ShowWindows(Dictionary<string,Action<Form,DataSet>> dictActions,Action actionOpen) {
			DataSet dataSet=new DataSet();
			Dictionary<string,Action<Form>> dictWindows=dictActions.ToDictionary(x => x.Key,x => new Action<Form>(form => x.Value(form,dataSet)));
			dictWindows[nameof(FormReportComplex)]=form => AddPage(dataSet,form);
			dictWindows[nameof(FormQuery)]=form => AddQuery(dataSet,form);
			dictWindows[nameof(FormUserQuery)]=form => AddQuery(dataSet,form);
			List<string> listSaid=SideHost.RunInWindows(dictWindows,actionOpen);
			if(listSaid.Exists(x => x.StartsWith(SideHost.FAILED,StringComparison.Ordinal) || x.StartsWith("Not possible",StringComparison.Ordinal))) {
				throw new ApplicationException(string.Join(" | ",listSaid));
			}
			DataTable tableSaid=MakeBeside("Said","Text");
			listSaid.ForEach(x => tableSaid.Rows.Add(x));
			dataSet.Tables.Add(tableSaid);
			return dataSet;
		}

		///<summary>Readable and raw.</summary>
		private static void AddQuery(DataSet dataSet,Form form) {
			if(form is FormUserQuery) {//its query runs in the background
				DateTime dateTimeEnd=DateTime.UtcNow.AddMinutes(1);
				while(WindowParts.Get<object?>(form,"_odThreadQuery")!=null || WindowParts.Get<GridOD>(form,"_gridResults").Columns.Count==0) {//the thread has ended a moment before the window has its rows
					if(DateTime.UtcNow>dateTimeEnd) {
						throw new TimeoutException("The query window has no rows after a minute.");
					}
					Application.DoEvents();
				}
			}
			//As it opens, and the raw rows behind it: the program writes its line of the Audit Trail once more each time that somebody switches between the two.
			List<string> listHeadings;
			List<string[]> listShown;
			List<string[]> listRaw;
			if(form is FormUserQuery) {
				GridOD gridOD=WindowParts.Get<GridOD>(form,"_gridResults");
				listHeadings=gridOD.Columns.Select(x => x.Heading).ToList();
				listShown=gridOD.ListGridRows.Select(x => x.Cells.Select(y => TrimBlank(y.Text)).ToArray()).ToList();
				listRaw=WindowParts.Get<List<List<string>>>(form,"_listListsRawData").Select(x => x.Select(y => TrimBlank(y)).ToArray()).ToList();
			}
			else {
				DataGridView dataGridView=WindowParts.Get<DataGridView>(form,"grid2");
				listHeadings=dataGridView.Columns.Cast<DataGridViewColumn>().Select(x => x.HeaderText).ToList();
				listShown=ToTexts((DataTable)dataGridView.DataSource);
				listRaw=ToTexts(WindowParts.Get<ReportSimpleGrid>(form,"_reportSimpleGrid").TableQ);
			}
			AddSorted(dataSet,"Shown",listHeadings,listShown);
			AddSorted(dataSet,"Raw",Enumerable.Repeat("",listRaw.Select(x => x.Length).DefaultIfEmpty(0).Max()),listRaw);
		}

		private static List<string[]> ToTexts(DataTable table) {
			return table.Select().Select(x => x.ItemArray.Select(y => TrimBlank(ODNumberText.ToStringNetFxIfNumber(y))).ToArray()).ToList();
		}

		private static void AddSorted(DataSet dataSet,string name,IEnumerable<string> headings,List<string[]> listRows) {
			DataTable table=new DataTable(name);
			AddColumns(table,headings);
			foreach(string[] arrayCells in listRows.OrderBy(x => string.Join("|",x),StringComparer.Ordinal)) {
				table.Rows.Add(arrayCells.Cast<object>().ToArray());
			}
			dataSet.Tables.Add(table);
		}

		///<summary>What the program stores when somebody opens a query window for the first time: before the two ways are compared (as SetupReads.After).</summary>
		private static void StoreFirstLook() {
			UserOdPref userOdPref=UserOdPrefs.GetFirstOrNewByUserAndFkeyType(Security.CurUser.UserNum,UserOdFkeyType.QueryMonitorHasStackTraces);
			if(userOdPref.IsNew) {
				userOdPref.ValueString="0";
				UserOdPrefs.Insert(userOdPref);
			}
		}

		///<summary>One of the two files of a program: written to a folder of its own, which goes again.</summary>
		private static ReadTrial MakeFile(string title,string internalName,string report,string window,string name) {
			return Make(title,readData => GetMonthsAndNone(readData,"appointment","AptDateTime","AptStatus="+(int)ApptStatus.Complete).Select(period =>
				MakeCase(ToText(period),internalName,report,ToRequest(period),window,(form,dataSet) => {
					string folder=Directory.CreateTempSubdirectory("opms-api-trial-report-").FullName;
					try {
						WindowParts.Get<DateTimePicker>(form,"dateTimeFrom").Value=period.from;
						WindowParts.Get<DateTimePicker>(form,"dateTimeTo").Value=period.to;
						SetText(form,"text"+name+"Folder",folder);
						SetText(form,"text"+name+"File","Sample.txt");
						WindowParts.Press(form,"butRun_Click");
						DataTable table=new DataTable("File");
						table.Columns.Add("Line");
						string file=Path.Combine(folder,"Sample.txt");
						if(File.Exists(file)) {
							File.ReadAllLines(file).Where(x => x!="").ToList().ForEach(x => table.Rows.Add(x));
						}
						dataSet.Tables.Add(table);
						DataTable tableLog=new DataTable("Log");//staff read there what is missing of a patient or a visit
						tableLog.Columns.Add("Line");
						WindowParts.Get<Control>(form,"textLog").Text.Replace(folder,"(folder)").Split(new[] { '\r','\n' },StringSplitOptions.RemoveEmptyEntries).ToList().ForEach(x => tableLog.Rows.Add(x));
						dataSet.Tables.Add(tableLog);
					}
					finally {
						Directory.Delete(folder,recursive:true);
					}
				})));
		}
		#endregion What a report is made of

		#region Raw
		private static IEnumerable<Choice> GetScreenings(ReadData readData) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"screengroup INNER JOIN screen ON screen.ScreenGroupNum=screengroup.ScreenGroupNum","screengroup.SGDate")) {
				yield return MakeChoice(period,"",form => ChooseCalendars(form,period));
			}
		}

		private static IEnumerable<Choice> GetPopulation(ReadData readData) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.C)) {
				yield return MakeChoice(period,"the first type of broken appointments",form => {
					ChooseCalendars(form,period);
					WindowParts.Get<OpenPmsDental.UI.ListBox>(form,"listAdjType").SetSelected(0);
				});
			}
		}

		///<summary>A word of the longest note, a wildcard in it, and what is nowhere.</summary>
		private static IEnumerable<Choice> GetPatientNotes(ReadData readData) {
			string word=GetUsual("SELECT ApptModNote FROM patient WHERE ApptModNote<>'' ORDER BY LENGTH(ApptModNote) DESC,PatNum LIMIT 1").Split(' ',StringSplitOptions.RemoveEmptyEntries)
				.FirstOrDefault(x => x.Length>2 && x.All(char.IsLetter))??"note";
			foreach(string text in new[] { word,word.Substring(0,1)+"_"+word.Substring(2),"zzqx" }) {
				yield return new Choice("\""+text+"\"",new ReportRunRequest { Text=text },form => SetText(form,"textPharse",text));
			}
		}

		private static void SelectFields(Form form,string list,Func<string,bool> funcIsChosen) {
			OpenPmsDental.UI.ListBox listBox=WindowParts.Get<OpenPmsDental.UI.ListBox>(form,list);
			listBox.ClearSelected();
			for(int i=0;i<listBox.Items.Count;i++) {
				if(funcIsChosen((string)listBox.Items.GetObjectAt(i))) {
					listBox.SetSelected(i);
				}
			}
			WindowParts.Press(form,list+"_SelectedIndexChanged");
		}

		///<param name="arrayChoices">For a field with a list of values: their places in it.</param>
		private static void AddCondition(Form form,string field,string comparison,string value,params int[] arrayChoices) {
			object dropListFilter=WindowParts.Get<object>(form,"DropListFilter");
			dropListFilter.GetType().GetProperty("SelectedItem")!.SetValue(dropListFilter,field);
			WindowParts.Press(form,"DropListFilter_SelectedIndexChanged");
			OpenPmsDental.UI.ListBox listConditions=WindowParts.Get<OpenPmsDental.UI.ListBox>(form,"listConditions");
			listConditions.SelectedIndex=Enumerable.Range(0,listConditions.Items.Count).First(x => listConditions.Items.GetTextShowingAt(x)==comparison);
			if(arrayChoices.Length>0) {
				OpenPmsDental.UI.ListBox listBox=WindowParts.Get<OpenPmsDental.UI.ListBox>(form,form is FormRpPatients ? "listBoxColumns" : "listOptions");
				arrayChoices.ToList().ForEach(x => listBox.SetSelected(x));
			}
			else {
				string box=form is FormRpReferrals ? "textBox" : field=="Age" ? "TextValidAge" : field.StartsWith("Birth",StringComparison.Ordinal) || field.Contains("Visit") || field.Contains("Complete") ? "TextDate" : "TextBox";
				SetText(form,box,value);
			}
			WindowParts.Press(form,"butAddFilter_Click");
		}

		private static IEnumerable<Choice> GetPatientsRaw(ReadData readData) {
			yield return new Choice("every field of every patient",new ReportRunRequest(),form => {
				SelectFields(form,"listPatientSelect",x => x!="TrophyFolder");//of a program that keeps it itself; the specification has none
				SelectFields(form,"listReferredToSelect",x => false);
			});
			yield return new Choice("with the referrals",new ReportRunRequest(),form => {
				SelectFields(form,"listPatientSelect",x => x=="LName" || x=="FName");
				SelectFields(form,"listReferredToSelect",x => true);
			});
			DateTime dateMiddle=new DateTime(1980,1,1);
			foreach((string field,string comparison,string value,int[] arrayChoices) in new (string,string,string,int[])[] {
				("LName","LIKE","a",new int[0]),
				("EstBalance",">","10.5",new int[0]),
				("Birthdate","<",dateMiddle.ToShortDateString(),new int[0]),
				("Birthday",">=",dateMiddle.AddMonths(6).ToShortDateString(),new int[0]),
				("Age",">","30",new int[0]),
				("First Visit Date",">",dateMiddle.ToShortDateString(),new int[0]),
				("Last Complete Proc",">",dateMiddle.ToShortDateString(),new int[0]),
				("Gender","<>","",new[] { 0 }),
				("PatStatus","=","",new[] { 0,1 }),
			}) {
				yield return new Choice(field+" "+comparison+" "+(arrayChoices.Length==0 ? value : "place "+string.Join(" and ",arrayChoices)),new ReportRunRequest(),form => {
					SelectFields(form,"listPatientSelect",x => x=="PatNum" || x=="LName" || x=="FName");
					AddCondition(form,field,comparison,value,arrayChoices);
				});
			}
		}

		private static IEnumerable<Choice> GetReferralsRaw(ReadData readData) {
			foreach((string field,string comparison,string value,int[] arrayChoices) in new (string,string,string,int[])[] { ("ReferralNum",">","0",new int[0]),("LName","LIKE","s",new int[0]),("IsHidden","=","",new[] { 0 }) }) {
				yield return new Choice(field+" "+comparison+" "+value,new ReportRunRequest(),form => {
					WindowParts.Press(form,"butAll_Click");
					AddCondition(form,field,comparison,value,arrayChoices);
				});
			}
		}

		///<summary>As the recall list opens it, for the patients that are due: every field.</summary>
		private static IEnumerable<ReadCase> GetRecallsRaw(ReadData readData) {
			List<long> listRecallNums=readData.GetNums("SELECT RecallNum FROM recall WHERE DateDue>'1900-01-01' ORDER BY RecallNum LIMIT 200");
			yield return MakeCaseOf(listRecallNums.Count.ToString(CultureInfo.InvariantCulture)+" recalls",EnumPermType.UserQuery,"RecallsRaw",new ReportRunRequest {
				Options=ReportRunL.ToOptions(("RecallNums",listRecallNums),("Fields",new List<string> { "LName" })) },() => ShowWindows(new Dictionary<string,Action<Form,DataSet>> {
				[nameof(FormRpRecall)]=(form,dataSet) => {
					WindowParts.Get<OpenPmsDental.UI.ListBox>(form,"listPatientSelect2").SetAll(true);
					WindowParts.Press(form,"listPatientSelect2_SelectedIndexChanged");
					WindowParts.Press(form,"butOK_Click");
				} },() => {
				using FormRpRecall formRpRecall=new FormRpRecall(listRecallNums);
				formRpRecall.ShowDialog();
			}));
		}

		private static IEnumerable<ReadCase> GetConfirmationsRaw(ReadData readData) {
			List<long> listAptNums=readData.GetNums("SELECT AptNum FROM appointment WHERE AptStatus="+(int)ApptStatus.Scheduled+" ORDER BY AptNum LIMIT 200");
			yield return MakeCaseOf(listAptNums.Count.ToString(CultureInfo.InvariantCulture)+" appointments",EnumPermType.UserQuery,"ConfirmationsRaw",new ReportRunRequest {
				Options=ReportRunL.ToOptions(("AptNums",listAptNums),("Fields",new List<string> { "LName" })) },() => ShowWindows(new Dictionary<string,Action<Form,DataSet>> {
				[nameof(FormRpConfirm)]=(form,dataSet) => {
					WindowParts.Get<OpenPmsDental.UI.ListBox>(form,"listSelect2").SetAll(true);
					WindowParts.Press(form,"butOK_Click");
				} },() => {
				using FormRpConfirm formRpConfirm=new FormRpConfirm(listAptNums.ToArray());
				formRpConfirm.ShowDialog();
			}));
		}
		#endregion Raw

		#region Public health
		private static IEnumerable<Choice> GetSealants(ReadData readData) {
			foreach(int year in new[] { YEAR_SEALANTS,_dateBefore.Year }) {
				string text=year.ToString(CultureInfo.InvariantCulture);
				yield return new Choice(text,new ReportRunRequest { Options=ReportRunL.ToOptions(("Year",year)) },form => SetText(form,"textYear",text));
			}
		}

		private static IEnumerable<Choice> GetUdsPlus(ReadData readData) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.C)) {
				yield return MakeChoice(period,"",form => {
					ChooseRange(form,"dateRangePicker",period);
					CheckAll(form,"checkAllProv");
					ChooseAllClinics(form,"comboClinics");
				});
			}
		}
		#endregion Public health

		#region From other windows
		private static void ChooseMonth(Form form,string calendar,DateTime date) {
			object monthCalendar=WindowParts.Get<object>(form,calendar);
			monthCalendar.GetType().GetMethod("SetDateSelected")!.Invoke(monthCalendar,new object[] { date });
		}

		private static IEnumerable<ReadCase> GetBalanceSheet(ReadData readData) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"journalentry","DateDisplayed")) {
				yield return MakeCaseOf("as of "+ToText(period.to),EnumPermType.Accounting,"BalanceSheet",new ReportRunRequest { AsOf=DateOnly.FromDateTime(period.to) },() => ShowWindows(
					new Dictionary<string,Action<Form,DataSet>> { [nameof(FormRpAccountingBalanceSheet)]=(form,dataSet) => {
						ChooseMonth(form,"monthCalendar",period.to);
						WindowParts.Press(form,"butOK_Click");
					} },() => {
					using FormRpAccountingBalanceSheet formRpAccountingBalanceSheet=new FormRpAccountingBalanceSheet();
					formRpAccountingBalanceSheet.ShowDialog();
				}));
			}
		}

		private static IEnumerable<ReadCase> GetLedgers(ReadData readData,string report,string window,Func<Form> funcNew) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"journalentry","DateDisplayed")) {
				yield return MakeCaseOf(ToText(period),EnumPermType.Accounting,report,ToRequest(period),() => ShowWindows(new Dictionary<string,Action<Form,DataSet>> { [window]=(form,dataSet) => {
						ChooseMonth(form,"monthCalendarStart",period.from);
						ChooseMonth(form,"monthCalendarEnd",period.to);
						WindowParts.Press(form,"butOK_Click");
					} },() => {
					using Form form=funcNew();
					form.ShowDialog();
				}));
			}
		}

		private static IEnumerable<ReadCase> GetSharedEmail(ReadData readData) {
			yield return MakeCaseOf("every patient",EnumPermType.Reports,"PatientsSharingEmail",new ReportRunRequest(),() => {
				List<PatientEmailShared>? listShared=null;
				DataSet dataSet=ShowWindows(new Dictionary<string,Action<Form,DataSet>>(),() => listShared=FormPatientEmailShared.ReadShared());
				DataTable table=new DataTable("List");
				AddColumns(table,new[] { "GroupEmail","PatNum","LName","FName","PatStatus","Birthdate","Email" });
				foreach(PatientEmailShared patientEmailShared in listShared??new List<PatientEmailShared>()) {
					table.Rows.Add(patientEmailShared.GroupEmail,patientEmailShared.PatNum,patientEmailShared.LName,patientEmailShared.FName,patientEmailShared.PatStatus,
						patientEmailShared.Birthdate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),patientEmailShared.Email);
				}
				dataSet.Tables.Add(table);
				return dataSet;
			});
		}

		private static IEnumerable<ReadCase> GetSupplyUsage(ReadData readData) {
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"supplyledger","DateTimeEntry")) {
				foreach(string radio in new[] { "radioByItem","radioByCode" }) {
					yield return new ReadCase(ToText(period)+", "+radio,() => ShowWindows(new Dictionary<string,Action<Form,DataSet>> { [nameof(FormSupplyUsageReport)]=(form,dataSet) => {
							ChooseDateTexts(form,period);
							ChooseRadio(form,radio);
							WindowParts.Press(form,"butRefresh_Click");
							dataSet.Tables.Add(MakeGridTable(form));
							dataSet.Tables.Add(MakeTexts(form,"labelTotal"));
						} },() => {
						using FormSupplyUsageReport formSupplyUsageReport=new FormSupplyUsageReport();
						formSupplyUsageReport.ShowDialog();
					}));
				}
			}
		}

		///<summary>The addresses that go on the labels. The window prints them, so it is not opened: its choices are made and OK is pressed as the program's own tests do it.</summary>
		private static IEnumerable<ReadCase> GetLaserLabels(ReadData readData) {
			long month=readData.GetNums("SELECT MONTH(Birthdate) FROM patient WHERE Birthdate>'1880-01-01' AND PatStatus=0 GROUP BY 1 ORDER BY COUNT(*) DESC,1 LIMIT 1").DefaultIfEmpty(1).First();
			foreach((string kind,int tab) in new[] { ("patients",0),("carriers",1),("birthdays",3) }) {
				yield return new ReadCase(kind,() => ShowWindows(new Dictionary<string,Action<Form,DataSet>> { [nameof(FormRpLaserLabels)]=(form,dataSet) => {
						SetText(form,"textStartName","A");
						SetText(form,"textEndName","Zz");
						Check(form,"checkActiveOnly",true);
						Check(form,"checkBirthdayActive",true);
						Check(form,"checkGroupByFamily",false);
						string monthText=month.ToString("00",CultureInfo.InvariantCulture);
						SetText(form,"textBirthdayFrom",monthText+"/01");
						SetText(form,"textBirthdayTo",monthText+"/28");
						SetText(form,"textInsCoStart","A");
						SetText(form,"textInsCoEnd","Zz");
						ChooseRadio(form,"radioButRange");
						object tabLabelSetup=WindowParts.Get<object>(form,"tabLabelSetup");
						tabLabelSetup.GetType().GetProperty("SelectedIndex")!.SetValue(tabLabelSetup,tab);
						WindowParts.Press(form,"butOK_Click");
						DataTable tableAddresses=WindowParts.Get<DataTable>(form,"AddrTable");
						DataTable table=new DataTable("Labels");
						string[] arrayColumns=new[] { "CarrierName","LName","FName","MiddleI","Address","Address2","City","State","Zip" }.Where(x => tableAddresses.Columns.Contains(x)).ToArray();
						AddColumns(table,arrayColumns);
						foreach(DataRow row in tableAddresses.Rows) {
							table.Rows.Add(arrayColumns.Select(x => (object)TrimBlank(row[x].ToString())).ToArray());
						}
						dataSet.Tables.Add(table);
					} },() => {
					using FormRpLaserLabels formRpLaserLabels=new FormRpLaserLabels();
					formRpLaserLabels.ShowDialog();
				}));
			}
		}
		#endregion From other windows

		#region Graphs
		private static readonly Dictionary<string,Func<object>> _dictGraphs=new Dictionary<string,Func<object>>(StringComparer.Ordinal) {
			["Graph.Adjustments"]=() => new DashboardCacheAdjustment(),
			["Graph.BrokenAdjustments"]=() => new DashboardCacheBrokenAdj(),
			["Graph.BrokenAppointments"]=() => new DashboardCacheBrokenAppt(),
			["Graph.BrokenProcs"]=() => new DashboardCacheBrokenProcedure(),
			["Graph.InsurancePayments"]=() => new DashboardCacheClaimPayment(),
			["Graph.CompletedProcs"]=() => new DashboardCacheCompletedProc(),
			["Graph.NewPatients"]=() => new DashboardCacheNewPatient(),
			["Graph.PatientPayments"]=() => new DashboardCachePaySplit(),
			["Graph.WriteOffs"]=() => new DashboardCacheWriteoff(),
			["Graph.AccountsReceivable"]=() => new DashboardCacheAR(),
		};

		///<summary>The points that a graph gets, for the user's clinics. Someone who sees only their own provider has that one, as the main window sets it.</summary>
		private static IEnumerable<ReadCase> GetGraph(ReadData readData,string report,Func<object> funcNew) {
			//a graph is asked for whole years: both months can be of one
			foreach((DateTime from,DateTime to) period in GetMonthsAndNone(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.C).DistinctBy(x => x.from.Year)) {
				foreach(bool isOfPeriod in new[] { true,false }) {
					if(!isOfPeriod && (period.from==_dateBefore || report=="Graph.AccountsReceivable")) {//these always have a period
						continue;
					}
					(DateTime from,DateTime to) days=(new DateTime(period.from.Year,1,1),new DateTime(period.from.Year,12,31));
					if(report=="Graph.AccountsReceivable") {//the program keeps each month that has ended: before the two ways are compared
						DashboardQueries.GetAR(days.from,days.to<DateTime.Today ? days.to : new DateTime(DateTime.Today.Year,DateTime.Today.Month,1),DashboardARs.Refresh(days.from));
					}
					yield return MakeCaseOf(isOfPeriod ? ToText(days) : "every day, asked from "+ToText(period.from),EnumPermType.GraphicalReports,report,ToRequest(days),() => {
						DashboardFilter dashboardFilter=new DashboardFilter { DateFrom=days.from,DateTo=days.to,UseDateFilter=isOfPeriod,UseProvFilter=false,ListClinicNums=Clinics.GetClinicNumsOfAll(readData.User) };
						return MakePoints(funcNew(),dashboardFilter);
					});
				}
			}
		}

		///<summary>The points as the picture shows them (DashboardCacheBase.Run): of all days where the program does not limit the query, without those before 1880, and what is below 0 for a clinic is none, as is every
		///clinic in a practice without them: its pictures can't be grouped by clinic, and the service leaves the column out. The amounts and counts of one day, provider and clinic are added up: the picture does so, and the program has a point for each patient where the service has one for all of them.</summary>
		private static DataTable MakePoints(object cache,DashboardFilter dashboardFilter) {
			dashboardFilter.UseDateFilter&=(bool)Invoke(cache,"AllowQueryDateFilter")!;
			IList listPoints=(IList)Invoke(cache,"GetCache",dashboardFilter)!;
			Invoke(cache,"RemoveBadData",listPoints);
			DataTable table=new DataTable("Points");
			FieldInfo[] arrayFields=listPoints.Count==0 ? Array.Empty<FieldInfo>() : listPoints[0]!.GetType().GetFields().Where(x => x.Name!="DashboardARNum").OrderBy(x => x.Name,StringComparer.Ordinal).ToArray();
			AddColumns(table,arrayFields.Select(x => x.Name));
			List<object[]> listRows=listPoints.Cast<object>().Select(x => arrayFields.Select(y => y.Name=="ClinicNum" ? (PrefC.HasClinicsEnabled ? Math.Max(0,(long)y.GetValue(x)!) : 0L) : y.GetValue(x)!).ToArray()).ToList();
			int indexVal=Array.FindIndex(arrayFields,x => x.Name=="Val");
			int indexCount=Array.FindIndex(arrayFields,x => x.Name=="Count");
			if(indexVal>=0 && indexCount>=0) {//the months of Accounts Receivable are no points
				listRows=listRows.GroupBy(x => string.Join("|",x.Where((y,index) => index!=indexVal && index!=indexCount).Select(ToPointText)),StringComparer.Ordinal).Select(x => {
					object[] arrayValues=x.First();
					arrayValues[indexVal]=x.Sum(y => (double)y[indexVal]);
					arrayValues[indexCount]=x.Sum(y => (long)y[indexCount]);
					return arrayValues;
				}).ToList();
			}
			foreach(object[] arrayTexts in listRows.Select(x => x.Select(y => (object)ToPointText(y)).ToArray()).OrderBy(x => string.Join("|",x),StringComparer.Ordinal)) {
				table.Rows.Add(arrayTexts);
			}
			return table;
		}

		private static object? Invoke(object cache,string method,params object[] arrayArguments) {
			try {
				return cache.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!.Invoke(cache,arrayArguments);
			}
			catch(TargetInvocationException ex) when(ex.InnerException!=null) {
				ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
				throw;
			}
		}

		private static string ToPointText(object? value) {
			return value switch {
				double number => number.ToStringNetFx("f2",CultureInfo.InvariantCulture),
				DateTime date => date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
				_ => Convert.ToString(value,CultureInfo.InvariantCulture)??"",
			};
		}
		#endregion Graphs
	}
}
