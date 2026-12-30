// READS-G10: what the Appointments module asks for one patient or appointment (docs/port-notes/READS-APPT.md, part 7): the search for an opening, from the module and from Advanced Search, Other Appointments, and
// Edit Lab Case.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace ApiTrialTests.Reads {
	public static class OpeningReads {
		public const string SEARCH="Search for an opening";
		public const string ADVANCED="Advanced search for an opening";
		public const string OTHER="Other Appointments";
		public const string LAB_CASE="Edit Lab Case";
		private const string TABLE=ReadResult.NAME+".";
		///<summary>The windows search two years. Within this many days there is an opening for nearly everybody, and what the program does for each day is the same.</summary>
		private const int DAYS=120;

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial(SEARCH) { Operations=new[] { ApiOperations.SearchAppointmentOpenings },Rights=new[] { EnumPermType.AppointmentsModule },Cases=x => GetSearchCases(x,isAdvanced:false) };
			yield return new ReadTrial(ADVANCED) { Operations=new[] { ApiOperations.SearchAppointmentOpenings },Rights=new[] { EnumPermType.AppointmentsModule },Cases=x => GetSearchCases(x,isAdvanced:true) };
			yield return new ReadTrial(OTHER) { Operations=new[] { ApiOperations.GetPatientAppointments },Rights=new[] { EnumPermType.AppointmentsModule,EnumPermType.FamilyModule,EnumPermType.AccountModule,EnumPermType.TPModule,
					EnumPermType.ChartModule,EnumPermType.ImagingModule,EnumPermType.ManageModule },
				Cases=x => GetPatNums(x).Select(y => new ReadCase("PatNum "+y,() => ShowOtherDirect(y),() => ShowOtherRouted(y)) { Rules=new ReadRules {
					Keys={ [TABLE+"Family"]="PatNum",[TABLE+"Appointments"]="AptNum",[TABLE+"Unscheduled"]="AptNum" },OrderColumns={ [TABLE+"Appointments"]="AptDateTime" },TablesWithoutOrder=new[] { TABLE+"Unscheduled" } } }) };
			yield return new ReadTrial(LAB_CASE) { Operations=new[] { ApiOperations.GetLabCaseEdit },Rights=new[] { EnumPermType.AppointmentsModule,EnumPermType.ChartModule,EnumPermType.TPModule },
				Cases=x => x.GetNums("SELECT LabCaseNum FROM labcase ORDER BY AptNum>0 DESC,PlannedAptNum>0 DESC,LabCaseNum DESC LIMIT 15")
					.Concat(x.GetNums("SELECT DISTINCT labcase.LabCaseNum FROM labcase INNER JOIN sheetfield ON sheetfield.FieldName='LabCaseNum' AND sheetfield.FieldValue=labcase.LabCaseNum ORDER BY labcase.LabCaseNum DESC LIMIT 5"))
					.Distinct().Select(y => new ReadCase("LabCaseNum "+y,() => ShowLabCaseDirect(y),() => ShowLabCaseRouted(y))) };
		}

		private static DataTable Add(DataSet dataSet,string name,params string[] arrayColumns) {
			DataTable table=dataSet.Tables.Add(name);
			arrayColumns.ToList().ForEach(x => table.Columns.Add(x,typeof(object)));
			return table;
		}

		private static string ToText(DateTime dateTime) {
			return dateTime.Year<1880 ? "" : dateTime.ToString("yyyy-MM-dd HH:mm",CultureInfo.InvariantCulture);
		}

		#region Search
		///<summary>Where it is looked for: one clinic, or the operatories of a view, as the windows have it where no clinic is chosen.</summary>
		private sealed class Place {
			public string Name="";
			public List<long>? ClinicNums;
			public long ApptViewNum;
			///<summary>As the windows work them out from the database.</summary>
			public List<long> ListOpNums=new List<long>();
			public List<long> ListClinicNums=new List<long>();
		}

		private static List<Place> GetPlaces(ReadData readData) {
			if(!PrefC.HasClinicsEnabled) {
				return new List<Place> { new Place { Name="every operatory",ListOpNums=Operatories.GetDeepCopy(isShort:true).Select(x => x.OperatoryNum).ToList() } };
			}
			List<Place> listPlaces=readData.GetClinicNums().Where(x => x>0).Take(2).Select(x => new Place { Name="ClinicNum "+x,ClinicNums=new List<long> { x },ListClinicNums=new List<long> { x },
				ListOpNums=Operatories.GetOpsForClinic(x).Select(y => y.OperatoryNum).ToList() }).ToList();
			if(!readData.User.ClinicIsRestricted) {
				foreach(long apptViewNum in readData.GetNums("SELECT apptview.ApptViewNum FROM apptview INNER JOIN apptviewitem ON apptviewitem.ApptViewNum=apptview.ApptViewNum AND apptviewitem.OpNum>0 WHERE apptview.ClinicNum=0 "
					+"GROUP BY apptview.ApptViewNum ORDER BY COUNT(*) DESC,apptview.ApptViewNum LIMIT 1"))
				{
					List<Operatory> listOperatories=Operatories.GetOperatories(Operatories.GetOpNumsForUserod(ApptViewItems.GetOpsForView(apptViewNum),readData.User),isShort:true);
					listPlaces.Add(new Place { Name="ApptViewNum "+apptViewNum,ApptViewNum=apptViewNum,ListOpNums=listOperatories.Select(x => x.OperatoryNum).ToList(),
						ListClinicNums=listOperatories.Select(x => x.ClinicNum).Distinct().ToList() });
				}
			}
			return listPlaces;
		}

		///<summary>For appointments of different lengths: with their own provider, with two, in a part of the day, in blockouts of a type, and by the type of the appointment.</summary>
		private static IEnumerable<ReadCase> GetSearchCases(ReadData readData,bool isAdvanced) {
			DateTime dateAfter=readData.Now.Date;
			DateTime dateBefore=dateAfter.AddDays(DAYS+1);
			List<long> listAptNums=readData.GetNums("SELECT MAX(AptNum) FROM appointment INNER JOIN patient ON patient.PatNum=appointment.PatNum WHERE AptStatus IN ("+(int)ApptStatus.Scheduled+","+(int)ApptStatus.UnschedList+") "
				+"AND ProvNum>0 GROUP BY LENGTH(Pattern) ORDER BY 1 DESC LIMIT 3");
			listAptNums.AddRange(readData.GetNums("SELECT AptNum FROM appointment INNER JOIN appointmenttype ON appointmenttype.AppointmentTypeNum=appointment.AppointmentTypeNum WHERE BlockoutTypes<>'' AND ProvNum>0 ORDER BY AptNum LIMIT 1"));
			List<long> listProvNumsBusy=readData.GetNums("SELECT ProvNum FROM schedule WHERE SchedType="+(int)ScheduleType.Provider+" AND SchedDate>CURDATE() AND ProvNum>0 GROUP BY ProvNum ORDER BY COUNT(*) DESC,ProvNum LIMIT 2");
			List<long> listBlockoutTypes=readData.GetNums("SELECT BlockoutType FROM schedule WHERE SchedType="+(int)ScheduleType.Blockout+" AND BlockoutType>0 AND SchedDate>CURDATE() GROUP BY BlockoutType ORDER BY COUNT(*) DESC,BlockoutType LIMIT 2");
			foreach(Place place in GetPlaces(readData)) {
				foreach(long aptNum in listAptNums.Distinct()) {
					List<long> listProvNumsOwn=new List<long> { Appointments.GetOneApt(aptNum).ProvNum };
					ReadCase Make(string name,List<long> listProvNums,TimeSpan before,TimeSpan after,List<long> listTypes) {
						return new ReadCase("AptNum "+aptNum+", "+place.Name+", "+name,() => ShowOpenings(SearchDirect(aptNum,place,dateAfter,dateBefore,listProvNums,before,after,listTypes,isAdvanced)),() => {
							AppointmentOpeningFinder appointmentOpeningFinder=new AppointmentOpeningFinder(aptNum,dateAfter.AddDays(1),dateBefore.AddDays(-1)) { ListProvNums=listProvNums.ToList(),StartsBefore=before,StartsAfter=after,
								ApptViewNum=place.ApptViewNum,ListClinicNums=place.ClinicNums,IsByAppointmentType=!isAdvanced,ListBlockoutTypes=listTypes.ToList(),DaysWanted=isAdvanced ? 15 : 10 };
							appointmentOpeningFinder.Run(CancellationToken.None);
							return ShowOpenings(appointmentOpeningFinder.GetFound());
						});
					}
					yield return Make("the own provider",listProvNumsOwn,TimeSpan.Zero,TimeSpan.Zero,new List<long>());
					yield return Make("the providers "+string.Join(" and ",listProvNumsBusy),listProvNumsBusy,TimeSpan.Zero,TimeSpan.Zero,new List<long>());
					yield return Make("in the morning",listProvNumsBusy,TimeSpan.FromHours(12),TimeSpan.Zero,new List<long>());
					yield return Make("from two o'clock on",listProvNumsBusy,TimeSpan.Zero,TimeSpan.FromHours(14),new List<long>());
					if(isAdvanced && listBlockoutTypes.Count>0 && PrefC.GetInt(PrefName.AppointmentSearchBehavior)!=(int)SearchBehaviorCriteria.ProviderTime) {//by the provider's time alone the window asks for a provider
						yield return Make("in blockouts of the types "+string.Join(" and ",listBlockoutTypes),new List<long>(),TimeSpan.Zero,TimeSpan.Zero,listBlockoutTypes);
					}
					if(isAdvanced && listBlockoutTypes.Count>0) {
						yield return Make("in blockouts of the types "+string.Join(" and ",listBlockoutTypes)+", with a provider",listProvNumsBusy.Take(1).ToList(),TimeSpan.Zero,TimeSpan.Zero,listBlockoutTypes);
					}
				}
			}
		}

		///<summary>As FormApptSearchAdvanced and as the search of ControlAppt.</summary>
		private static List<ScheduleOpening> SearchDirect(long aptNum,Place place,DateTime dateAfter,DateTime dateBefore,List<long> listProvNums,TimeSpan before,TimeSpan after,List<long> listTypes,bool isAdvanced) {
			List<long> listProvNumsAsked=listProvNums.ToList();
			if(!isAdvanced) {
				string blockoutTypes=AppointmentTypes.GetOne(Appointments.GetOneApt(aptNum).AppointmentTypeNum)?.BlockoutTypes??"";
				List<long>? listTypesOfAppointment=blockoutTypes=="" ? null : blockoutTypes.Split(",",StringSplitOptions.RemoveEmptyEntries).Select(x => PIn.Long(x,hasExceptions:false)).ToList();
				return ApptSearch.GetSearchResultsForBlockouts(aptNum,dateAfter,dateBefore,listProvNumsAsked,place.ListOpNums.ToList(),place.ListClinicNums.ToList(),before,after,listTypesOfAppointment,dateCount:10,isAnyOfTypes:true);
			}
			if(listTypes.Count>0) {
				listProvNumsAsked.Insert(0,0);//providers don't matter for blockouts
				return ApptSearch.GetSearchResultsForBlockouts(aptNum,dateAfter,dateBefore,listProvNumsAsked,place.ListOpNums.ToList(),place.ListClinicNums.ToList(),before,after,listTypes.ToList(),dateCount:15);
			}
			return ApptSearch.GetSearchResults(aptNum,dateAfter,dateBefore,listProvNumsAsked,place.ListOpNums.ToList(),place.ListClinicNums.ToList(),before,after,new List<long> { 0 },resultCount:15);
		}

		private static DataTable ShowOpenings(List<ScheduleOpening> listScheduleOpenings) {
			DataTable table=new DataTable(ReadResult.NAME);
			foreach(string column in new[] { "DateTimeAvail","ProvNum","OpNum","BlockoutDefNum" }) {
				table.Columns.Add(column,typeof(object));
			}
			listScheduleOpenings.ForEach(x => table.Rows.Add(ToText(x.DateTimeAvail),x.ProvNum,x.OpNum,x.BlockoutDefNum));
			return table;
		}
		#endregion Search

		#region Other Appointments
		///<summary>With the most appointments, planned ones, unscheduled ones, a recall, a large family, and one who was merged.</summary>
		private static List<long> GetPatNums(ReadData readData) {
			List<long> listPatNums=new List<long>();
			void Add(string command) => listPatNums.AddRange(readData.GetNums(command));
			Add("SELECT PatNum FROM appointment GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 5");
			foreach(ApptStatus apptStatus in new[] { ApptStatus.Planned,ApptStatus.UnschedList,ApptStatus.Broken,ApptStatus.PtNote }) {
				Add("SELECT PatNum FROM appointment WHERE AptStatus="+(int)apptStatus+" GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 3");
			}
			Add("SELECT PatNum FROM recall WHERE IsDisabled=1 ORDER BY PatNum LIMIT 1");
			Add("SELECT Guarantor FROM patient WHERE Guarantor>0 GROUP BY Guarantor ORDER BY COUNT(*) DESC,Guarantor LIMIT 2");
			Add("SELECT PatNumFrom FROM patientlink ORDER BY PatientLinkNum LIMIT 1");
			return TreatPlanReads.GetOnlyShown(readData,listPatNums);
		}

		private static DataSet ShowOtherDirect(long patNum) {
			Family family=Patients.GetFamily(patNum);
			List<PatientLink> listPatientLinks=PatientLinks.GetMergeLinks(family.ListPats.Select(x => x.PatNum).ToList());
			List<OpenPmsDentalBusiness.Recall> listRecalls=Recalls.GetList(family.ListPats.ToList()).FindAll(x => x.RecallTypeNum==RecallTypes.PerioType || x.RecallTypeNum==RecallTypes.ProphyType);
			return ShowOther(family.GetPatient(patNum),family.ListPats[0].FamFinUrgNote,family.ListPats.Where(x => !PatientLinks.WasPatientMerged(x.PatNum,listPatientLinks)),listRecalls,Appointments.GetApptOthersForPat(patNum),
				Appointments.GetUnschedApptsForPat(patNum),Appointments.HasOutstandingAppts(patNum));
		}

		private static DataSet ShowOtherRouted(long patNum) {
			AppointmentsOfPatient appointmentsOfPatient=AppointmentsOfPatient.Read(patNum)!;
			return ShowOther(appointmentsOfPatient.Patient,appointmentsOfPatient.ListFamily.Count==0 ? "" : appointmentsOfPatient.ListFamily[0].FamFinUrgNote,appointmentsOfPatient.ListFamily,appointmentsOfPatient.ListRecalls,
				appointmentsOfPatient.ListApptOthers,appointmentsOfPatient.ListUnscheduled,appointmentsOfPatient.HasOutstanding(DateTime.Today));
		}

		private static DataSet ShowOther(Patient patient,string famFinUrgNote,IEnumerable<Patient> family,List<OpenPmsDentalBusiness.Recall> listRecalls,List<ApptOther> listApptOthers,List<Appointment> listUnscheduled,bool hasOutstanding) {
			DataSet dataSet=new DataSet();
			Add(dataSet,"Patient","PatNum","Name","PatStatus","ApptModNote","FamFinUrgNote","PlannedIsDone","AskToArriveEarly","PriProv","SecProv","ClinicNum","DateFirstVisit","HasOutstanding").Rows.Add(patient.PatNum,patient.GetNameLF(),
				patient.PatStatus,patient.ApptModNote??"",famFinUrgNote??"",patient.PlannedIsDone,patient.AskToArriveEarly,patient.PriProv,patient.SecProv,Math.Max(0,patient.ClinicNum),ToText(patient.DateFirstVisit),hasOutstanding);
			DataTable table=Add(dataSet,"Family","PatNum","Name","Position","Gender","Age","DateDue","DateScheduled","IsDisabled");
			foreach(Patient member in family) {
				OpenPmsDentalBusiness.Recall? recall=listRecalls.FindLast(x => x.PatNum==member.PatNum);//the window takes the last
				table.Rows.Add(member.PatNum,member.GetNameLF(),member.Position,member.Gender,member.Age,ToText(recall?.DateDue??DateTime.MinValue),ToText(recall?.DateScheduled??DateTime.MinValue),recall?.IsDisabled??false);
			}
			table=Add(dataSet,"Appointments","AptNum","AptStatus","NextAptNum","ProvNum","ClinicNum","AptDateTime","Pattern","ProcDescript","Note","Op");
			listApptOthers.ForEach(x => table.Rows.Add(x.AptNum,x.AptStatus,x.NextAptNum,x.ProvNum,Math.Max(0,x.ClinicNum),ToText(x.AptDateTime),x.Pattern??"",x.ProcDescript??"",x.Note??"",x.Op));
			table=Add(dataSet,"Unscheduled","AptNum","AptDateTime","ProcDescript");
			listUnscheduled.ForEach(x => table.Rows.Add(x.AptNum,ToText(x.AptDateTime),x.ProcDescript??""));
			return dataSet;
		}
		#endregion Other Appointments

		#region Lab case
		private static DataSet ShowLabCaseDirect(long labCaseNum) {
			LabCase labCase=LabCases.GetOne(labCaseNum);
			Appointment? Get(long aptNum) => aptNum==0 ? null : Appointments.GetOneApt(aptNum);
			return ShowLabCase(labCase,LabCaseProducts.GetForLabCase(labCaseNum),Patients.GetPat(labCase.PatNum),Get(labCase.AptNum),Get(labCase.PlannedAptNum),Sheets.GetLabSlip(labCase.PatNum,labCaseNum)?.SheetNum??0);
		}

		private static DataSet ShowLabCaseRouted(long labCaseNum) {
			LabCaseWindow labCaseWindow=LabCaseReads.GetWindow(labCaseNum)!;
			return ShowLabCase(labCaseWindow.LabCase,labCaseWindow.ListLabCaseProducts,labCaseWindow.Patient,labCaseWindow.Appointment,labCaseWindow.AppointmentPlanned,labCaseWindow.LabSlipSheetNum);
		}

		private static DataSet ShowLabCase(LabCase labCase,List<LabCaseProduct> listLabCaseProducts,Patient? patient,Appointment? appointment,Appointment? appointmentPlanned,long sheetNumSlip) {
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(FamilyReads.MakeRows("LabCase",new[] { labCase }));
			dataSet.Tables.Add(FamilyReads.MakeRows("Products",listLabCaseProducts));
			string Describe(Appointment? shown) => shown==null ? "" : shown.AptNum+" "+shown.AptStatus+" "+ToText(shown.AptDateTime)+" "+shown.ProcDescript;
			Add(dataSet,"Beside","Patient","Appointment","Planned","Slip").Rows.Add(patient?.GetNameLF()??"",Describe(appointment),Describe(appointmentPlanned),sheetNumSlip);
			return dataSet;
		}
		#endregion Lab case
	}
}
