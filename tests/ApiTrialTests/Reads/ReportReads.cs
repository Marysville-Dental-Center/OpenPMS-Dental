// READS-G10: the standard reports (RD-8, docs/port-notes/READS-REPORTS.md), as staff open them: from the Reports menu, with the choices made in the report's own window. What the page or the list then shows is
// compared: titles, columns, rows in their order, sums. Not the picture of the page: both ways draw it from these tables with the same code (tests/BPROCTests, ReportsByApi*DbTests).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using DataConnectionBase;
using OpenPmsDental;
using OpenPmsDental.ReportingComplex;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsTestsShared;

namespace ApiTrialTests.Reads {
	public static partial class ReportReads {
		public const string PRODUCTION="Report, Production and Income";
		public const string ADJUSTMENTS="Report, Adjustments";
		public const string UNFINALIZED="Report, Unfinalized Insurance Payments";
		public const string REFERRED="Report, Referred Procedure Tracking";
		///<summary>Nothing was done in it.</summary>
		private static readonly DateTime _dateBefore=new DateTime(1950,1,1);

		public static IEnumerable<ReadTrial> GetGroups3To5() {
			return GetLists().Concat(GetRaw());
		}

		public static IEnumerable<ReadTrial> Get() {
			yield return Make(PRODUCTION,GetProductionCases);
			yield return Make(ADJUSTMENTS,GetAdjustmentsCases);
			//A list of what is open, without a period
			yield return Make(UNFINALIZED,GetUnfinalizedCases);
			foreach(ReadTrial readTrial in GetMore().Concat(GetGroups3To5())) {
				yield return readTrial;
			}
			//A list with an operation of its own, page by page
			yield return new ReadTrial(REFERRED) { Covers=new[] { "ReportLists.Send" },Rights=new[] { EnumPermType.Reports },Writes=new[] { EnumPermType.Reports },IsLineEachTime=true,Cases=GetReferredCases,
				Operations=new[] { ApiOperations.ListProceduresReferred } };
		}

		///<summary>The menu writes a line for each report that it opens, the service one within an hour.</summary>
		private static ReadTrial Make(string name,Func<ReadData,IEnumerable<ReadCase>> cases) {
			return new ReadTrial(name) { Covers=new[] { "ReportRuns.Run" },Rights=new[] { EnumPermType.Reports },Writes=new[] { EnumPermType.Reports },IsLineEachHour=true,Cases=cases,
				NameOfLine=string.Join(", ",name.Split(", ").Take(2)),//"Report, Unearned Income" of "Report, Unearned Income, net"
				Operations=new[] { ApiOperations.RunReport,ApiOperations.GetReportRun,ApiOperations.ListReportRunRows } };
		}

		#region The cases
		///<summary>The first and the last day of the two months with the most rows. Blank days are no month.</summary>
		private static List<(DateTime from,DateTime to)> GetMonths(ReadData readData,string table,string column,string where="TRUE") {
			return readData.GetDates("SELECT DATE_FORMAT("+column+",'%Y-%m-01') FROM "+table+" WHERE "+column+">'1900-01-01' AND "+where+" GROUP BY 1 ORDER BY COUNT(*) DESC,1 DESC LIMIT 2").Select(x => ToMonth(x)).ToList();
		}

		private static (DateTime from,DateTime to) ToMonth(DateTime date) {
			return (date,date.AddMonths(1).AddDays(-1));
		}

		private static string ToText((DateTime from,DateTime to) period) {
			return period.from.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+" to "+period.to.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		private static ReportRunRequest ToRequest((DateTime from,DateTime to) period) {
			return new ReportRunRequest { DateFrom=DateOnly.FromDateTime(period.from),DateTo=DateOnly.FromDateTime(period.to) };
		}

		///<summary>As it opens it shows the clinic that the user works in: for one who works in all of them, what has none.</summary>
		private static IEnumerable<ReadCase> GetUnfinalizedCases(ReadData readData) {
			ReadCase MakeUnfinalized(string name,Action<Form> actionChoose) {
				return MakeCase(name,DisplayReports.ReportNames.UnfinalizedInsPay,"UnfinalizedInsPay",new ReportRunRequest(),nameof(FormRpUnfinalizedInsPay),(form,dataSet) => {
					actionChoose(form);
					dataSet.Tables.Add(MakeGridTable(form));
				});
			}
			yield return MakeUnfinalized("as it opens",form => { });
			yield return MakeUnfinalized("every clinic",form => {
				ChooseAllClinics(form,"comboClinics");
				WindowParts.Press(form,"butRefresh_Click");
			});
			yield return MakeUnfinalized("every clinic, carriers with \"zz\"",form => {
				ChooseAllClinics(form,"comboClinics");
				WindowParts.Type(form,"textCarrier","zz");
				WindowParts.Press(form,"butRefresh_Click");
			});
		}

		private static IEnumerable<ReadCase> GetProductionCases(ReadData readData) {
			ReadCase MakeProduction((DateTime from,DateTime to) period,string view,string writeOffs,bool isUnearned) {
				return MakeCase(view+" "+ToText(period)+", "+writeOffs+(isUnearned ? ", with unearned" : ""),"ODMoreOptions","ProductionIncome",ToRequest(period),nameof(FormRpProdInc),(form,dataSet) => {
					WindowParts.Get<RadioButton>(form,"radio"+view).Checked=true;
					WindowParts.Get<RadioButton>(form,"radioWriteoff"+writeOffs).Checked=true;
					Check(form,"checkUnearned",isUnearned);
					ChooseAll(form);
					if(PrefC.HasClinicsEnabled) {
						Check(form,"checkClinicInfo",true);
						Check(form,"checkClinicBreakdown",true);
					}
					WindowParts.Get<Control>(form,"textDateFrom").Text=period.from.ToShortDateString();
					WindowParts.Get<Control>(form,"textDateTo").Text=period.to.ToShortDateString();
					WindowParts.Press(form,"butOK_Click");
				});
			}
			foreach((DateTime from,DateTime to) period in GetMonths(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.C)) {
				yield return MakeProduction(period,"Monthly","Pay",true);
				yield return MakeProduction(period,"Monthly","Proc",false);
				yield return MakeProduction(period,"Monthly","Both",true);
				yield return MakeProduction(period,"Daily","Both",true);
				yield return MakeProduction(period,"Provider","Pay",false);
			}
			foreach((DateTime from,DateTime to) period in GetMonths(readData,"procedurelog","ProcDate","ProcStatus="+(int)ProcStat.C).Take(1)) {
				yield return MakeProduction((new DateTime(period.from.Year,1,1),new DateTime(period.from.Year,12,31)),"Annual","Both",true);
			}
			yield return MakeProduction(ToMonth(_dateBefore),"Monthly","Pay",true);
		}

		private static IEnumerable<ReadCase> GetAdjustmentsCases(ReadData readData) {
			ReadCase MakeAdjustments((DateTime from,DateTime to) period,string choice,Action<Form> actionChoose) {
				return MakeCase(ToText(period)+choice,"ODAdjustments","Adjustments",ToRequest(period),nameof(FormRpAdjSheet),(form,dataSet) => {
					WindowParts.Get<MonthCalendarOD>(form,"date1").SelectionStart=period.from;
					WindowParts.Get<MonthCalendarOD>(form,"date2").SelectionStart=period.to;
					ChooseAll(form);
					actionChoose(form);
					WindowParts.Press(form,"butOK_Click");
				});
			}
			foreach((DateTime from,DateTime to) period in GetMonths(readData,"adjustment","AdjDate")) {
				yield return MakeAdjustments(period,"",x => { });
				if(PrefC.HasClinicsEnabled && !readData.User.ClinicIsRestricted) {
					yield return MakeAdjustments(period,", what has no clinic and the first clinic",form => {
						Check(form,"checkAllClin",false);
						OpenPmsDental.UI.ListBox listClin=WindowParts.Get<OpenPmsDental.UI.ListBox>(form,"listClin");
						listClin.ClearSelected();
						listClin.SetSelected(0);
						listClin.SetSelected(1);
					});
				}
				List<long> listShown=Defs.GetDefsForCategory(DefCat.AdjTypes,true).Select(x => x.DefNum).ToList();//as the window lists them
				foreach(long defNum in readData.GetNums("SELECT AdjType FROM adjustment GROUP BY AdjType ORDER BY COUNT(*) DESC,AdjType").Where(listShown.Contains).Take(1)) {
					yield return MakeAdjustments(period,", AdjType "+defNum.ToString(CultureInfo.InvariantCulture),form => {
						Check(form,"checkAllAdjs",false);
						WindowParts.Get<OpenPmsDental.UI.ListBox>(form,"listType").SetSelected(listShown.IndexOf(defNum));
					});
				}
			}
			yield return MakeAdjustments(ToMonth(_dateBefore),"",x => { });
		}

		private static IEnumerable<ReadCase> GetReferredCases(ReadData readData) {
			ReadCase MakeReferred((DateTime from,DateTime to) period,bool isWithCompleted) {
				Func<object?> open=() => Open(DisplayReports.ReportNames.ReferredProcTracking,nameof(FormReferralProcTrack),(form,dataSet) => {
					WindowParts.Get<Control>(form,"textDateFrom").Text=period.from.ToShortDateString();
					WindowParts.Get<Control>(form,"textDateTo").Text=period.to.ToShortDateString();
					Check(form,"checkComplete",isWithCompleted);
					WindowParts.Press(form,"butRefresh_Click");
					dataSet.Tables.Add(MakeGridTable(form));
				});
				return new ReadCase(ToText(period)+(isWithCompleted ? ", with completed" : ""),open,
					Security.IsAuthorized(EnumPermType.Reports,true) ? open : () => ReportLists.GetProceduresReferred(period.from,period.to,isWithCompleted));//as in MakeCase
			}
			foreach((DateTime from,DateTime to) period in GetMonths(readData,"refattach","RefDate","ProcNum<>0")) {
				yield return MakeReferred(period,false);
				yield return MakeReferred(period,true);
			}
			yield return MakeReferred(ToMonth(_dateBefore),true);
		}
		#endregion The cases

		#region The window
		private static void Check(Form form,string box,bool isChecked) {
			WindowParts.Get<OpenPmsDental.UI.CheckBox>(form,box).Checked=isChecked;
		}

		///<summary>Every provider, unless the window has only the user's own, and every clinic.</summary>
		private static void ChooseAll(Form form) {
			OpenPmsDental.UI.CheckBox checkAllProv=WindowParts.Get<OpenPmsDental.UI.CheckBox>(form,"checkAllProv");
			checkAllProv.Checked=checkAllProv.Enabled;
			if(!checkAllProv.Enabled) {
				WindowParts.Get<OpenPmsDental.UI.ListBox>(form,"listProv").SetAll(true);//all that they have there: themselves
			}
			if(PrefC.HasClinicsEnabled) {
				Check(form,"checkAllClin",true);
			}
		}

		///<summary>The menu does not open a report for a user who may not run it. So that the service is asked all the same, the question is then put without the window: it has to refuse.</summary>
		///<param name="internalName">Of the entry in the menu.</param>
		///<param name="actionInWindow">Chooses and presses OK; for a window that shows the list itself, takes what it shows.</param>
		private static ReadCase MakeCase(string name,string internalName,string report,ReportRunRequest reportRunRequest,string window,Action<Form,DataSet> actionInWindow) {
			Func<object?> open=() => Open(internalName,window,actionInWindow);
			return new ReadCase(name,open,Security.IsAuthorized(EnumPermType.Reports,true) ? open : () => new ReportRuns().Run(report,reportRunRequest));
		}

		///<summary>The middle initial that only the API's name has on this page (decided, READS-REPORTS). A name as it is stored gets it, when it can be only one.</summary>
		private static void AddInitials(DataSet dataSet) {
			using DataTable tablePatients=new DataConnection().GetTable("SELECT LName,FName,MiddleI FROM patient");
			Dictionary<string,string[]> dictNames=tablePatients.Rows.Cast<DataRow>().GroupBy(x => TrimBlank(x["LName"]+", "+x["FName"]),x => TrimBlank(x["LName"]+", "+x["FName"]+" "+x["MiddleI"]))
				.ToDictionary(x => x.Key,x => x.Distinct().ToArray());
			foreach(DataTable table in dataSet.Tables) {
				foreach(DataColumn dataColumn in table.Columns.Cast<DataColumn>().Where(x => x.ColumnName.EndsWith(" Patient",StringComparison.Ordinal))) {
					foreach(DataRow dataRow in table.Rows) {
						if(dictNames.TryGetValue((string)dataRow[dataColumn],out string[]? arrayNames) && arrayNames.Length==1) {
							dataRow[dataColumn]=arrayNames[0];
						}
					}
				}
			}
		}

		private static DataSet Open(string internalName,string window,Action<Form,DataSet> actionInWindow) {
			DataSet dataSet=new DataSet();
			List<string> listSaid=SideHost.RunInWindows(new Dictionary<string,Action<Form>> { [window]=form => actionInWindow(form,dataSet),[nameof(FormReportComplex)]=form => AddPage(dataSet,form) },() => {
				DisplayReport displayReport=DisplayReports.GetByInternalName(internalName)??throw new InvalidOperationException("The Reports menu has no "+internalName+".");
				using Control controlMain=new Control();//on whose screen the main window is
				using Form? form=FormReportsMore.OpenReportHelper(displayReport,DateTime.Today) switch {//as the main window does, but waiting for it
					ReportNonModalSelection.UnfinalizedInsPay => new FormRpUnfinalizedInsPay(),
					ReportNonModalSelection.OutstandingIns => new FormRpOutstandingIns(),
					ReportNonModalSelection.IncompleteProcNotes => new FormRpProcNote(controlMain),
					ReportNonModalSelection.ODProcsOverpaid => new FormRpProcOverpaid(),
					ReportNonModalSelection.PatPortionUncollected => new FormRpPatPortionUncollected(),
					ReportNonModalSelection.UnsentClaim => new FormRpClaimNotSent(),
					ReportNonModalSelection.ProcNotBilledIns => new FormRpProcNotBilledIns(controlMain),
					ReportNonModalSelection.DPPOvercharged => new FormRpDPPOvercharged(),
					ReportNonModalSelection.CustomAging => new FormRpCustomAging(),
					ReportNonModalSelection.TreatmentFinder => new FormRpTreatmentFinder(),
					ReportNonModalSelection.Shown => Application.OpenForms.Cast<Form>().Last(x => x.GetType().Name==window),//open already
					_ => null,
				};
				if(form?.Visible==true) {//without a dialog, so nobody else presses anything in it; a second opening would lay it out twice
					actionInWindow(form,dataSet);
					form.Close();
					return;
				}
				form?.ShowDialog();
			});
			if(listSaid.Exists(x => x.StartsWith(SideHost.FAILED,StringComparison.Ordinal) || x.StartsWith("Not possible",StringComparison.Ordinal))) {
				throw new ApplicationException(string.Join(" | ",listSaid));//else both ways failing alike would be the same
			}
			if(internalName=="ODBrokenAppointments" && !ReportRuns.IsByApi("BrokenAppointments")) {
				AddInitials(dataSet);
			}
			DataTable tableSaid=MakeBeside("Said","Text");
			listSaid.ForEach(x => tableSaid.Rows.Add(x));
			dataSet.Tables.Add(tableSaid);
			return dataSet;
		}
		#endregion The window

		#region What it shows
		///<param name="funcPatNum">Of a row: for a list whose names are allowed to differ, so that a row is still held against that of the same patient.</param>
		///<param name="reportWithInitial">Incomplete Procedure Notes and Patient Portion Uncollected name a patient without the middle initial, and through the API with it (READS-REPORTS, "Built: group 2").
		///Their second column is compared as it is then: the program's own name, exactly as it is stored, gets the initial. So the initial has to be the right one.</param>
		private static DataTable MakeGridTable(Form form,string grid="gridMain",Func<GridRow,string>? funcPatNum=null,string reportWithInitial="") {
			GridOD gridOD=WindowParts.Get<GridOD>(form,grid);
			DataTable table=new DataTable("List");
			AddColumns(table,gridOD.Columns.Select(x => x.Heading).Concat(funcPatNum==null ? Array.Empty<string>() : new[] { "PatNum" }));
			foreach(GridRow gridRow in gridOD.ListGridRows) {
				table.Rows.Add(gridRow.Cells.Select(x => (object)TrimBlank(x.Text)).Concat(funcPatNum==null ? Array.Empty<object>() : new object[] { funcPatNum(gridRow) }).ToArray());
			}
			if(reportWithInitial!="" && !ReportRuns.IsByApi(reportWithInitial)) {
				Dictionary<string,Patient> dictPatients=Patients.GetMultPats(table.Rows.Cast<DataRow>().Select(x => PIn.Long((string)x[table.Columns.Count-1])).Distinct().ToList()).ToDictionary(x => x.PatNum.ToString(CultureInfo.InvariantCulture));
				foreach(DataRow dataRow in table.Rows) {
					if(dictPatients.TryGetValue((string)dataRow[table.Columns.Count-1],out Patient? patient) && (string)dataRow[1]==TrimBlank(patient.LName+", "+patient.FName)) {
						dataRow[1]=TrimBlank(patient.LName+", "+patient.FName+" "+patient.MiddleI);//a blank at the end of the first name counts now
					}
				}
			}
			return table;
		}

		///<summary>What stands around the rows: compared, and not counted as data.</summary>
		private static DataTable MakeBeside(string name,params string[] arrayColumns) {
			DataTable table=new DataTable(name);
			table.ExtendedProperties[ReadTable.BESIDE]=true;
			foreach(string column in arrayColumns) {
				table.Columns.Add(column);
			}
			return table;
		}

		///<summary>Two may have the same heading.</summary>
		private static void AddColumns(DataTable table,IEnumerable<string> headings) {
			foreach(string heading in headings) {
				table.Columns.Add((table.Columns.Count+1).ToString(CultureInfo.InvariantCulture)+" "+heading);
			}
		}

		///<summary>The program's name of a patient without a middle initial ends with a blank, the service's does not (READS-REPORTS, "Built: the first three reports"). Nobody sees it.</summary>
		private static string TrimBlank(string? text) {
			return (text??"").TrimEnd(' ');
		}

		///<summary>The page's texts, and each of its tables as its Export writes it, which is as the page shows it. A table goes by its title, so that one more (the clinic of an old row,
		///for example) is told as that table and does not set all that follow against their neighbours.</summary>
		private static void AddPage(DataSet dataSet,Form form) {
			ReportComplex reportComplex=WindowParts.Get<ReportComplex>(form,"_myReport");
			(string file,string pages)=ReportPages.PrintSubmitted(reportComplex);//printing it works out the sums below the tables
			DataTable tableTexts=MakeBeside("Texts","Text");
			void AddText(string place,object text) => tableTexts.Rows.Add(place+": "+text);//so that a difference says where it stands
			string title=form.Text;
			if(reportComplex.AsOfText!="") {
				title=title.Replace(" - as of "+reportComplex.AsOfText,"");//when the rows were read: only an answer has it
			}
			AddText("Title bar",title);
			AddText("Pages",pages.Split("\r\n").Length);
			string[] arrayLines=file.Split("\r\n");
			int line=0;
			int count=0;//of the tables without a title
			List<string> listPlaces=new List<string>();
			foreach(ReportObject reportObject in reportComplex.ReportObjects) {
				if(!(reportObject is QueryObject queryObject)) {
					if(!string.IsNullOrWhiteSpace(reportObject.StaticText)) {
						AddText("Page",reportObject.StaticText);
					}
					continue;
				}
				string titleTable=queryObject.GetGroupTitle().StaticText;
				string place=titleTable.Trim().Replace("\r\n"," ");
				if(place=="") {
					count++;
					place="Table"+count.ToString(CultureInfo.InvariantCulture);
				}
				for(int i=2;dataSet.Tables.Contains(place);i++) {//two with the same title
					place=Regex.Replace(place,@" \(no\. \d+\)$","")+" (no. "+i.ToString(CultureInfo.InvariantCulture)+")";
				}
				listPlaces.Add(place);
				line+=titleTable.Split("\r\n").Length;
				DataTable table=new DataTable(place);
				AddColumns(table,arrayLines[line++].Split('\t'));
				for(int i=0;i<queryObject.ExportTable.Rows.Count;i++) {
					string[] arrayCells=arrayLines[line++].Split('\t');
					if(arrayCells.Skip(table.Columns.Count).Any(x => x!="")) {
						throw new InvalidOperationException(place+" has a row with more cells than columns.");
					}
					table.Rows.Add(arrayCells.Take(table.Columns.Count).Select(x => (object)TrimBlank(x)).ToArray());
				}
				dataSet.Tables.Add(table);
				AddText(place+", sums",string.Join(" ",arrayLines[line++].Split(new[] { '\t',' ' },StringSplitOptions.RemoveEmptyEntries)));
				foreach(ReportObject reportObjectBelow in queryObject.ReportObjects) {
					if(reportObjectBelow.SectionType==AreaSectionType.GroupFooter && reportObjectBelow.ObjectType==ReportObjectType.TextObject && !string.IsNullOrWhiteSpace(reportObjectBelow.StaticText)) {
						AddText(place+", "+reportObjectBelow.Name,reportObjectBelow.StaticText);
					}
				}
			}
			if(line!=arrayLines.Length-1) {//the last one is blank
				throw new InvalidOperationException("The file has "+(arrayLines.Length-1)+" lines, and the page's tables "+line+".");
			}
			AddText("Tables",string.Join(" | ",listPlaces));
			dataSet.Tables.Add(tableTexts);
		}
		#endregion What it shows
	}
}
