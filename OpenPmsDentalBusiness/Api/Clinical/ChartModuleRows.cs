// READS-CHART (docs/port-notes/READS-CHART.md, 1.2): the rows of the Chart's progress notes in an answer of getChartModule, made into the tables that ProgNotesRaw reads from the database, so that
// ChartModules.MakeProgNotes makes the same grid of either. The answer has every kind of row; what the boxes of the module leave out is left out here, without another question.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.Clinical {
	///<summary>One row of the answer as the program uses it.</summary>
	public sealed class ChartRow {
		private static readonly string _operationId=ApiOperations.GetChartModule.OperationId;

		public ChartModuleRow Row { get; }
		///<summary>The patient's own when the answer does not say.</summary>
		public long PatNum { get; }
		///<summary>The day it stands under, with its time.</summary>
		public DateTime DateTimeRow { get; }
		///<summary>That day alone, whatever the time: an old row can have one below 0 or beyond the day.</summary>
		public DateTime DateRow { get; }
		public TimeSpan Time { get; }
		public bool IsLaboratoryGone => Row.LabCase?.IsLaboratoryGone==true;
		///<summary>0: none.</summary>
		public long SheetDefNum => Row.Sheet?.SheetDefNum??0;

		///<summary>Throws ApiException for a row without what its kind needs.</summary>
		public ChartRow(ChartModuleRow chartModuleRow,long patNum) {
			Row=chartModuleRow;
			PatNum=chartModuleRow.PatNum??patNum;
			Time=ParseTime(chartModuleRow.Time,nameof(ChartModuleRow.Time));
			DateRow=chartModuleRow.Date==null ? DateTime.MinValue : chartModuleRow.Date.Value.ToDateTime(TimeOnly.MinValue);
			DateTimeRow=chartModuleRow.Date==null || (DateRow==DateTime.MinValue && Time<TimeSpan.Zero) ? DateTime.MinValue : DateRow+Time;
			object? details=chartModuleRow.ObjectType switch {
				"Procedure" => chartModuleRow.Procedure,
				"Appointment" => chartModuleRow.Appointment,
				"Task" => chartModuleRow.Task,
				"Email" => chartModuleRow.Email,
				"LabCase" => chartModuleRow.LabCase,
				"Rx" => chartModuleRow.Rx,
				"Sheet" => chartModuleRow.Sheet,
				"EForm" => chartModuleRow.EForm,
				"ChartLetter" => chartModuleRow.ChartLetter,
				_ => chartModuleRow,//a commlog can be without; a questionnaire has none
			};
			if(details==null) {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,"a row of the progress notes");
			}
		}

		///<summary>A TIME column holds -838:59:59 to 838:59:59, so the hours can have three digits and a sign.</summary>
		public static TimeSpan ParseTime(string? time,string field) {
			if(string.IsNullOrEmpty(time)) {
				return TimeSpan.Zero;
			}
			Match match=Regex.Match(time,@"^(-?)([0-9]{1,3}):([0-5][0-9]):([0-5][0-9])\z");
			if(!match.Success) {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,field);
			}
			int GetPart(int idx) => int.Parse(match.Groups[idx].Value,CultureInfo.InvariantCulture);
			TimeSpan timeSpan=new TimeSpan(GetPart(2),GetPart(3),GetPart(4));
			return match.Groups[1].Value=="-" ? timeSpan.Negate() : timeSpan;
		}

		///<summary>The number of a status or kind. An old row can hold none, which the answer calls None or leaves out.</summary>
		public static int ToNumber<T>(string? name,string field) where T:struct,Enum {
			if(string.IsNullOrEmpty(name) || (name=="None" && !Enum.TryParse(name,out T _))) {
				return 0;
			}
			return Convert.ToInt32(SetupListCalls.ToEnum<T>(name,_operationId,field),CultureInfo.InvariantCulture);
		}

		public static DateTime ToDate(DateOnly? dateOnly) {
			return dateOnly?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
		}

		///<summary>A signed one is 1; one of which only some boxes are signed is in between.</summary>
		public double GetSigPresent() {
			return Row.Signed switch { "Yes" => 1,"Partly" => 0.5,_ => 0 };
		}
	}

	public static class ChartModuleRows {
		///<summary>As ProgNotesRaw.FromDatabase leaves out what the filters do. listChartRows: of one or more answers. listPatients: the family. dictNames: the others whom the answer names.</summary>
		public static ProgNotesRaw ToRaw(long patNum,bool isAuditMode,ChartModuleFilters chartModuleFilters,IReadOnlyList<ChartRow> listChartRows,
			IReadOnlyDictionary<long,List<ChartModuleProcNote>> dictProcNotes,IReadOnlyList<Patient> listPatients,IReadOnlyDictionary<long,Patient> dictNames)
		{
			Dictionary<long,ProcedureCode> dictProcedureCodes=new Dictionary<long,ProcedureCode>();
			ProgNotesRaw progNotesRaw=new ProgNotesRaw { PatNum=patNum,IsAuditMode=isAuditMode,FuncGetProcCode=x => GetProcedureCode(x,dictProcedureCodes),
				FuncGetProcGroupItems=() => GetProcGroupItems(listChartRows) };
			IEnumerable<ChartRow> GetKind(string objectType) => listChartRows.Where(x => x.Row.ObjectType==objectType);
			Patient? GetPatient(long patNumRow) => listPatients.FirstOrDefault(x => x.PatNum==patNumRow)??dictNames.GetValueOrDefault(patNumRow);
			if(chartModuleFilters.ShowTreatPlan || chartModuleFilters.ShowCompleted || chartModuleFilters.ShowExisting || chartModuleFilters.ShowReferred || chartModuleFilters.ShowConditions) {
				progNotesRaw.TableProcs=MakeProcs(GetKind("Procedure"),dictProcedureCodes);
				progNotesRaw.TableNotes=MakeNotes(GetKind("Procedure"),dictProcNotes);
				progNotesRaw.HashSetLingualClassV=GetKind("Procedure").Where(x => x.Row.Procedure!.IsLingualClassV==true).Select(x => x.Row.ObjectNum).ToHashSet();
			}
			if(chartModuleFilters.ShowCommLog) {
				bool IsShown(long patNumRow) {
					return patNumRow==patNum || chartModuleFilters.ShowSuperFamilyCommLog || (chartModuleFilters.ShowFamilyCommLog && listPatients.Any(x => x.PatNum==patNumRow));
				}
				progNotesRaw.TableComm=MakeComm(GetKind("Commlog").Where(x => IsShown(x.PatNum)),GetPatient);
			}
			if(chartModuleFilters.ShowFormPat) {
				progNotesRaw.TableForm=MakeTable(("FormDateTime",typeof(DateTime)),("FormPatNum",typeof(long)));
				foreach(ChartRow chartRow in GetKind("Questionnaire")) {
					progNotesRaw.TableForm.Rows.Add(chartRow.DateTimeRow,chartRow.Row.ObjectNum);
				}
			}
			if(chartModuleFilters.ShowRX) {
				progNotesRaw.TableRx=MakeRx(GetKind("Rx"));
			}
			if(chartModuleFilters.ShowLabCases) {
				progNotesRaw.TableLab=MakeLab(GetKind("LabCase"));
			}
			if(chartModuleFilters.ShowTasks) {
				progNotesRaw.TableTask=MakeTasks(GetKind("Task"),GetPatient);
				Dictionary<long,string> dictPaths=GetKind("Task").GroupBy(x => x.Row.Task!.TaskListNum??0).ToDictionary(x => x.Key,x => x.First().Row.Task!.TaskListPath??"");
				progNotesRaw.FuncGetTaskListPath=x => dictPaths.GetValueOrDefault(x,"");
				progNotesRaw.DictTaskNotes=GetKind("Task").GroupBy(x => x.Row.ObjectNum).ToDictionary(x => x.Key,x => (x.First().Row.Task!.Notes??new List<ChartModuleRowTaskNotesItem>())
					.Select(y => new TaskNote { TaskNoteNum=y.TaskNoteNum,TaskNum=x.Key,UserNum=y.UserNum??0,DateTimeNote=PracticeClock.FromApi(y.DateTimeNote),Note=y.Note }).ToList());
			}
			progNotesRaw.TableApt=MakeApt(GetKind("Appointment").Where(x => chartModuleFilters.ShowAppointments || x.Row.Appointment!.AptStatus==nameof(ApptStatus.Planned)));
			if(chartModuleFilters.ShowEmail) {
				progNotesRaw.TableEmail=MakeEmail(GetKind("Email"));
			}
			if(chartModuleFilters.ShowSheetsEForms) {
				progNotesRaw.TableSheet=MakeSheets(GetKind("Sheet"));
				progNotesRaw.TableEForm=MakeEForms(GetKind("EForm"));
				progNotesRaw.TableChartLetters=MakeChartLetters(GetKind("ChartLetter"));
				progNotesRaw.DictCloneFNames=GetKind("Sheet").Concat(GetKind("EForm")).Select(x => x.PatNum).Where(x => x!=patNum).Distinct().ToDictionary(x => x,x => GetPatient(x)?.FName??"");
			}
			return progNotesRaw;
		}

		///<summary>Of every group note, in the order of the answer.</summary>
		public static List<ProcGroupItem> GetProcGroupItems(IEnumerable<ChartRow> listChartRows) {
			return listChartRows.Where(x => x.Row.Procedure?.GroupProcNums!=null).SelectMany(x => x.Row.Procedure!.GroupProcNums!.Select(y => new ProcGroupItem { GroupNum=x.Row.ObjectNum,ProcNum=y })).ToList();
		}

		private static DataTable MakeTable(params (string name,Type type)[] arrayColumns) {
			DataTable table=new DataTable();
			foreach((string name,Type type) in arrayColumns) {
				table.Columns.Add(name,type);
			}
			return table;
		}

		///<summary>A code that is not in the list is as the database's own reading has it: without a name.</summary>
		private static ProcedureCode GetProcedureCode(long codeNum,Dictionary<long,ProcedureCode> dictProcedureCodes) {
			if(!dictProcedureCodes.TryGetValue(codeNum,out ProcedureCode? procedureCode)) {
				procedureCode=ProcedureCodes.GetFirstOrDefault(x => x.CodeNum==codeNum)??new ProcedureCode();
				dictProcedureCodes[codeNum]=procedureCode;
			}
			return procedureCode;
		}

		private static DataTable MakeProcs(IEnumerable<ChartRow> listChartRows,Dictionary<long,ProcedureCode> dictProcedureCodes) {
			DataTable table=MakeTable(("Abbr",typeof(string)),("AbbrDesc",typeof(string)),("AptDateTime",typeof(DateTime)),("BaseUnits",typeof(int)),("ClinicNum",typeof(long)),("CodeNum",typeof(long)),
				("DateEntryC",typeof(DateTime)),("DateTP",typeof(DateTime)),("Descript",typeof(string)),("Dx",typeof(long)),("HideGraphics",typeof(int)),("HL7ProcAttachNum",typeof(string)),("IsLocked",typeof(int)),
				("LaymanTerm",typeof(string)),("Priority",typeof(long)),("ProcCode",typeof(string)),("ProcDate",typeof(DateTime)),("ProcFee",typeof(double)),("ProcNum",typeof(long)),("ProcNumLab",typeof(long)),
				("ProcTime",typeof(TimeSpan)),("ProcTimeEnd",typeof(TimeSpan)),("Prognosis",typeof(long)),("ProvNum",typeof(string)),("ProcStatus",typeof(int)),("Surf",typeof(string)),("ToothNum",typeof(string)),
				("ToothRange",typeof(string)),("UnitQty",typeof(int)));
			foreach(ChartRow chartRow in listChartRows) {
				ChartModuleProcedure procedure=chartRow.Row.Procedure!;
				ProcedureCode procedureCode=GetProcedureCode(procedure.CodeNum,dictProcedureCodes);
				Provider? provider=GetProvider(chartRow.Row.ProvNum??0);
				DataRow row=table.NewRow();
				row["Abbr"]=provider?.Abbr??"";
				row["AbbrDesc"]=procedureCode.AbbrDesc??"";
				row["AptDateTime"]=PracticeClock.FromApi(procedure.AptDateTime);
				row["BaseUnits"]=procedure.BaseUnits??0;
				row["ClinicNum"]=chartRow.Row.ClinicNum??0;
				row["CodeNum"]=procedure.CodeNum;
				row["DateEntryC"]=ChartRow.ToDate(procedure.DateEntryC);
				row["DateTP"]=ChartRow.ToDate(procedure.DateTP);
				row["Descript"]=procedureCode.Descript??"";
				row["Dx"]=procedure.Dx??0;
				row["HideGraphics"]=procedure.HideGraphics==true ? 1 : 0;
				row["HL7ProcAttachNum"]=procedure.IsHL7Sent==true ? "1" : "";
				row["IsLocked"]=procedure.IsLocked==true ? 1 : 0;
				row["LaymanTerm"]=procedureCode.LaymanTerm??"";
				row["Priority"]=procedure.Priority??0;
				row["ProcCode"]=procedureCode.ProcCode??"";
				row["ProcDate"]=chartRow.DateRow;
				row["ProcFee"]=(double)(procedure.ProcFee??0);
				row["ProcNum"]=chartRow.Row.ObjectNum;
				row["ProcNumLab"]=procedure.ProcNumLab??0;
				row["ProcTime"]=chartRow.Time;
				row["ProcTimeEnd"]=ChartRow.ParseTime(procedure.ProcTimeEnd,nameof(procedure.ProcTimeEnd));
				row["Prognosis"]=procedure.Prognosis??0;
				row["ProvNum"]=provider==null ? "" : provider.ProvNum.ToString(CultureInfo.InvariantCulture);
				row["ProcStatus"]=ChartRow.ToNumber<ProcStat>(procedure.ProcStatus,nameof(procedure.ProcStatus));
				row["Surf"]=procedure.Surf??"";
				row["ToothNum"]=procedure.ToothNum??"";
				row["ToothRange"]=procedure.ToothRange??"";
				row["UnitQty"]=procedure.UnitQty??0;
				table.Rows.Add(row);
			}
			return table;
		}

		///<summary>Hidden ones too; null for none.</summary>
		private static Provider? GetProvider(long provNum) {
			return provNum==0 ? null : Providers.GetFirstOrDefault(x => x.ProvNum==provNum);
		}

		private static DataTable MakeNotes(IEnumerable<ChartRow> listChartRows,IReadOnlyDictionary<long,List<ChartModuleProcNote>> dictProcNotes) {
			DataTable table=MakeTable(("ProcNum",typeof(long)),("ProcNoteNum",typeof(long)),("EntryDateTime",typeof(DateTime)),("UserNum",typeof(long)),("Note",typeof(string)),("SigPresent",typeof(int)),
				("UserNum2",typeof(long)),("Sig2Present",typeof(int)));
			foreach(ChartRow chartRow in listChartRows) {
				List<ChartModuleProcNote>? listNotes=chartRow.Row.Procedure!.Notes;
				if(chartRow.Row.Procedure.IsNoteLeftOut==true) {
					listNotes=dictProcNotes.GetValueOrDefault(chartRow.Row.ObjectNum);
					if(listNotes==null) {//on its way
						table.Rows.Add(chartRow.Row.ObjectNum,0,DateTime.MinValue,0,Lans.g("ChartModule","(the note is being loaded)"),0,0,0);
						continue;
					}
				}
				foreach(ChartModuleProcNote note in listNotes??new List<ChartModuleProcNote>()) {
					table.Rows.Add(chartRow.Row.ObjectNum,note.ProcNoteNum,PracticeClock.FromApi(note.EntryDateTime),note.UserNum??0,note.Note??"",note.IsSigned==true ? 1 : 0,note.UserNum2??0,note.IsSigned2==true ? 1 : 0);
				}
			}
			return table;
		}

		private static DataTable MakeComm(IEnumerable<ChartRow> listChartRows,Func<long,Patient?> funcGetPatient) {
			DataTable table=MakeTable(("CommlogNum",typeof(long)),("CommDateTime",typeof(DateTime)),("DateTimeEnd",typeof(DateTime)),("CommType",typeof(long)),("Note",typeof(string)),("PatNum",typeof(long)),
				("UserNum",typeof(long)),("FName",typeof(string)),("LName",typeof(string)),("CommSource",typeof(int)),("SigPresent",typeof(int)));
			foreach(ChartRow chartRow in listChartRows) {
				Patient? patient=funcGetPatient(chartRow.PatNum);
				ChartModuleRowCommlog? commlog=chartRow.Row.Commlog;
				table.Rows.Add(chartRow.Row.ObjectNum,chartRow.DateTimeRow,PracticeClock.FromApi(commlog?.DateTimeEnd),commlog?.CommType??0,chartRow.Row.Note??"",chartRow.PatNum,chartRow.Row.UserNum??0,
					patient?.FName??"",patient?.LName??"",ChartRow.ToNumber<CommItemSource>(commlog?.CommSource,"CommSource"),chartRow.Row.Signed==null ? 0 : 1);
			}
			return table;
		}

		private static DataTable MakeRx(IEnumerable<ChartRow> listChartRows) {
			DataTable table=MakeTable(("RxNum",typeof(long)),("RxDate",typeof(DateTime)),("Drug",typeof(string)),("Disp",typeof(string)),("ProvNum",typeof(long)),("Notes",typeof(string)),("PharmacyNum",typeof(long)),
				("UserNum",typeof(long)),("RxType",typeof(int)),("DateTStamp",typeof(DateTime)));
			foreach(ChartRow chartRow in listChartRows) {
				ChartModuleRowRx rx=chartRow.Row.Rx!;
				table.Rows.Add(chartRow.Row.ObjectNum,chartRow.DateTimeRow.Date,rx.Drug??"",rx.Disp??"",chartRow.Row.ProvNum??0,chartRow.Row.Note??"",rx.PharmacyNum??0,chartRow.Row.UserNum??0,
					ChartRow.ToNumber<RxTypes>(rx.RxType,"RxType"),PracticeClock.FromApi(rx.DateTStamp));
			}
			return table;
		}

		private static DataTable MakeLab(IEnumerable<ChartRow> listChartRows) {
			DataTable table=MakeTable(("LabCaseNum",typeof(long)),("LaboratoryNumFound",typeof(long)),("Description",typeof(string)),("Phone",typeof(string)),("DateTimeCreated",typeof(DateTime)),
				("DateTimeDue",typeof(DateTime)),("DateTimeSent",typeof(DateTime)),("DateTimeRecd",typeof(DateTime)),("DateTimeChecked",typeof(DateTime)),("Instructions",typeof(string)));
			foreach(ChartRow chartRow in listChartRows) {
				ChartModuleRowLabCase labCase=chartRow.Row.LabCase!;
				table.Rows.Add(chartRow.Row.ObjectNum,chartRow.IsLaboratoryGone ? 0 : labCase.LaboratoryNum,labCase.LaboratoryName,labCase.LaboratoryPhone??"",chartRow.DateTimeRow,
					PracticeClock.FromApi(labCase.DateTimeDue),PracticeClock.FromApi(labCase.DateTimeSent),PracticeClock.FromApi(labCase.DateTimeRecd),PracticeClock.FromApi(labCase.DateTimeChecked),chartRow.Row.Note??"");
			}
			return table;
		}

		private static DataTable MakeTasks(IEnumerable<ChartRow> listChartRows,Func<long,Patient?> funcGetPatient) {
			DataTable table=MakeTable(("TaskNum",typeof(long)),("attachmentCount",typeof(int)),("ObjectType",typeof(int)),("PatNum",typeof(long)),("FName",typeof(string)),("TaskStatus",typeof(int)),
				("TaskListNum",typeof(long)),("Descript",typeof(string)),("UserNum",typeof(long)),("DateTask",typeof(DateTime)),("DateTimeEntry",typeof(DateTime)));
			foreach(ChartRow chartRow in listChartRows) {
				ChartModuleRowTask task=chartRow.Row.Task!;
				bool isByEntry=chartRow.Time!=TimeSpan.Zero;//a due date has no time
				table.Rows.Add(chartRow.Row.ObjectNum,task.AttachmentCount??0,(int)TaskObjectType.Patient,chartRow.PatNum,funcGetPatient(chartRow.PatNum)?.FName??"",
					ChartRow.ToNumber<TaskStatusEnum>(task.TaskStatus,"TaskStatus"),task.TaskListNum??0,chartRow.Row.Note??"",chartRow.Row.UserNum??0,
					isByEntry ? DateTime.MinValue : chartRow.DateTimeRow,isByEntry ? chartRow.DateTimeRow : DateTime.MinValue);
			}
			return table;
		}

		private static DataTable MakeApt(IEnumerable<ChartRow> listChartRows) {
			DataTable table=MakeTable(("AptNum",typeof(long)),("ClinicNum",typeof(long)),("AptDateTime",typeof(DateTime)),("AptStatus",typeof(int)),("ProcDescript",typeof(string)),("Pattern",typeof(string)),
				("Note",typeof(string)));
			foreach(ChartRow chartRow in listChartRows) {
				ChartModuleRowAppointment appointment=chartRow.Row.Appointment!;
				table.Rows.Add(chartRow.Row.ObjectNum,chartRow.Row.ClinicNum??0,chartRow.DateTimeRow,ChartRow.ToNumber<ApptStatus>(appointment.AptStatus,"AptStatus"),appointment.ProcDescript??"",
					appointment.Pattern??"",chartRow.Row.Note??"");
			}
			return table;
		}

		private static DataTable MakeEmail(IEnumerable<ChartRow> listChartRows) {
			DataTable table=MakeTable(("EmailMessageNum",typeof(long)),("MsgDateTime",typeof(DateTime)),("Subject",typeof(string)),("BodyText",typeof(string)),("PatNum",typeof(long)),("SentOrReceived",typeof(int)),
				("UserNum",typeof(long)),("HideIn",typeof(int)),("HtmlType",typeof(int)));
			foreach(ChartRow chartRow in listChartRows) {
				ChartModuleRowEmail email=chartRow.Row.Email!;
				table.Rows.Add(chartRow.Row.ObjectNum,chartRow.DateTimeRow,email.Subject??"",chartRow.Row.Note??"",chartRow.PatNum,ChartRow.ToNumber<EmailSentOrReceived>(email.SentOrReceived,"SentOrReceived"),
					chartRow.Row.UserNum??0,(email.HideIn??new List<string>()).Sum(x => ChartRow.ToNumber<HideInFlags>(x,"HideIn")),ChartRow.ToNumber<EmailType>(email.HtmlType,"HtmlType"));
			}
			return table;
		}

		private static DataTable MakeSheets(IEnumerable<ChartRow> listChartRows) {
			DataTable table=MakeTable(("PatNum",typeof(long)),("Description",typeof(string)),("SheetNum",typeof(long)),("DocNum",typeof(long)),("IsDeleted",typeof(int)),("DateTimeSheet",typeof(DateTime)),
				("SheetType",typeof(int)),("SigPresent",typeof(double)));
			foreach(ChartRow chartRow in listChartRows) {
				ChartModuleRowSheet sheet=chartRow.Row.Sheet!;
				table.Rows.Add(chartRow.PatNum,sheet.Description??"",chartRow.Row.ObjectNum,sheet.DocNum??0,sheet.IsDeleted==true ? 1 : 0,chartRow.DateTimeRow,
					ChartRow.ToNumber<SheetTypeEnum>(sheet.SheetType,"SheetType"),chartRow.GetSigPresent());
			}
			return table;
		}

		private static DataTable MakeEForms(IEnumerable<ChartRow> listChartRows) {
			DataTable table=MakeTable(("PatNum",typeof(long)),("Description",typeof(string)),("EFormNum",typeof(long)),("DateTimeShown",typeof(DateTime)),("SigPresent",typeof(double)));
			foreach(ChartRow chartRow in listChartRows) {
				table.Rows.Add(chartRow.PatNum,chartRow.Row.EForm!.Description??"",chartRow.Row.ObjectNum,chartRow.DateTimeRow,chartRow.GetSigPresent());
			}
			return table;
		}

		private static DataTable MakeChartLetters(IEnumerable<ChartRow> listChartRows) {
			DataTable table=MakeTable(("DocNum",typeof(long)),("PatNum",typeof(long)),("Description",typeof(string)),("DateCreated",typeof(DateTime)),("ProvNum",typeof(long)),("UserNum",typeof(long)),
				("ChartLetterStatus",typeof(int)),("IsSigned",typeof(int)));
			foreach(ChartRow chartRow in listChartRows) {
				ChartModuleRowChartLetter chartLetter=chartRow.Row.ChartLetter!;
				table.Rows.Add(chartRow.Row.ObjectNum,chartRow.PatNum,chartLetter.Description??"",chartRow.DateTimeRow,chartRow.Row.ProvNum??0,chartRow.Row.UserNum??0,
					ChartRow.ToNumber<EnumChartLetterStatus>(chartLetter.ChartLetterStatus,"ChartLetterStatus"),chartRow.Row.Signed==null ? 0 : 1);
			}
			return table;
		}
	}
}
