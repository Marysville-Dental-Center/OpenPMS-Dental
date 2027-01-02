// READS-G10: windows that open with one answer each: the banding of Ortho Setup (docs/port-notes/READS-ORTHO.md, part 4), Edit Clinic, Edit Provider, the maintenance board and the appointments that a refusal names (READS-SETUP).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SecurityArea;
using DbAppointment=OpenPmsDentalBusiness.Appointment;
using DbClinic=OpenPmsDentalBusiness.Clinic;
using DbEquipment=OpenPmsDentalBusiness.Equipment;
using DbMaintItem=OpenPmsDentalBusiness.MaintItem;
using DbMaintRecord=OpenPmsDentalBusiness.MaintRecord;
using DbProcedure=OpenPmsDentalBusiness.Procedure;
using DbProvider=OpenPmsDentalBusiness.Provider;
using MaintBoard=OpenPmsDentalBusiness.MaintBoard;
using MaintWorkDays=OpenPmsDentalBusiness.MaintWorkDays;

namespace ApiTrialTests.Reads {
	public static class WindowReads {
		public const string BANDING="Ortho Setup, whether there was a banding";
		public const string CLINIC="Edit Clinic";
		public const string PROVIDER="Edit Provider";
		public const string BOARD="Maintenance board";
		public const string APPOINTMENTS="Appointments by their numbers";
		private const string TABLE=ReadResult.NAME+".";

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial(BANDING) { Operations=new[] { ApiRowTables.Get<DbProcedure>().List! },
				Rights=new[] { EnumPermType.ChartModule,EnumPermType.TPModule,EnumPermType.AppointmentsModule,EnumPermType.AccountModule,EnumPermType.ClaimView },Cases=GetBandingCases };
			yield return new ReadTrial(CLINIC) { Operations=new[] { ApiOperations.GetClinicWhole },Rights=new[] { EnumPermType.ClinicEdit },
				Cases=x => x.GetClinicNums().Where(y => y>0).Select(y => new ReadCase("ClinicNum "+y,() => ShowClinic(OpenPmsDentalBusiness.Crud.ClinicCrud.SelectOne(y),
					DefLinks.GetListByFKey(y,DefLinkType.ClinicSpecialty).Select(z => z.DefNum)),() => {
						(DbClinic clinic,List<long> listSpecialtyDefNums)=ClinicEdit.Read(y);
						return ShowClinic(clinic,listSpecialtyDefNums);
					})) };
			yield return new ReadTrial(PROVIDER) { Operations=new[] { ApiOperations.GetProviderWhole },Rights=new[] { EnumPermType.ProviderEdit,EnumPermType.AdminDentalStudents,EnumPermType.AdminDentalInstructors },
				Cases=x => x.GetNums("SELECT provider.ProvNum FROM provider LEFT JOIN providerclinic ON providerclinic.ProvNum=provider.ProvNum GROUP BY provider.ProvNum ORDER BY COUNT(providerclinic.ProviderClinicNum) DESC,provider.ProvNum LIMIT 12")
					.Select(y => new ReadCase("ProvNum "+y,() => ShowProvider(OpenPmsDentalBusiness.Crud.ProviderCrud.SelectOne(y),ProviderClinics.GetListForProvider(y)),() => {
						(DbProvider provider,List<ProviderClinic> listProviderClinics)=ProviderEdit.Read(y);
						return ShowProvider(provider,listProviderClinics);
					}) { Rules=new ReadRules { Keys={ [TABLE+"Numbers"]="ClinicNum" },TablesWithoutOrder=new[] { TABLE+"Numbers" } } }) };//each number is found by its clinic
			yield return new ReadTrial(BOARD) { Operations=new[] { ApiOperations.GetMaintBoard },Cases=x => new[] { new ReadCase("every item",ShowBoardDirect,ShowBoardRouted) } };
			yield return new ReadTrial(APPOINTMENTS) { Operations=new[] { ApiRowTables.Get<DbAppointment>().List! },Rights=new[] { EnumPermType.AppointmentsModule,EnumPermType.ChartModule },Cases=GetAppointmentCases };
		}

		private static DataTable Add(DataSet dataSet,string name,params string[] arrayColumns) {
			DataTable table=dataSet.Tables.Add(name);
			arrayColumns.ToList().ForEach(x => table.Columns.Add(x,typeof(object)));
			return table;
		}

		private static string ToDay(DateTime date) {
			return date.Year<1880 ? "" : date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}

		private static IEnumerable<ReadCase> GetBandingCases(ReadData readData) {
			List<long> listCodeNums=ProcedureCodes.GetOrthoBandingCodeNums();
			List<long> listPatNums=listCodeNums.Count==0 ? new List<long>()
				: readData.GetNums("SELECT DISTINCT PatNum FROM procedurelog WHERE CodeNum IN ("+string.Join(",",listCodeNums)+") AND PatNum IN (SELECT PatNum FROM patient) ORDER BY PatNum LIMIT 4");
			listPatNums.AddRange(readData.GetNums("SELECT PatNum FROM patplan WHERE PatNum IN (SELECT PatNum FROM patient) ORDER BY PatNum LIMIT 2"));
			return listPatNums.Distinct().Select(x => new ReadCase("PatNum "+x,() => Procedures.GetProcsByStatusForPat(x,ProcStat.C).Exists(y => listCodeNums.Contains(y.CodeNum)),
				() => ApiRows.List(new ProcedureFilter { PatNum=x }).Any(y => y.ProcStatus==ProcStat.C && listCodeNums.Contains(y.CodeNum))));
		}

		private static IEnumerable<ReadCase> GetAppointmentCases(ReadData readData) {
			List<long> listAptNums=readData.GetNums("SELECT AptNum FROM appointment WHERE AptStatus IN ("+(int)ApptStatus.Scheduled+","+(int)ApptStatus.Complete+") ORDER BY AptNum DESC LIMIT 30");
			yield return new ReadCase(listAptNums.Count+" appointments and one that is gone",() => ShowAppointments(Appointments.GetMultApts(listAptNums).OrderBy(x => x.AptDateTime).ThenBy(x => x.AptNum)),
				() => ShowAppointments(AppointmentConflicts.Get(listAptNums.Append(9999999999))));
		}

		private static DataTable ShowAppointments(IEnumerable<DbAppointment> appointments) {
			return FamilyReads.MakeRows(ReadResult.NAME,appointments,nameof(DbAppointment.AptNum),nameof(DbAppointment.PatNum),nameof(DbAppointment.AptStatus),nameof(DbAppointment.AptDateTime),nameof(DbAppointment.Pattern),
				nameof(DbAppointment.Op),nameof(DbAppointment.ProvNum),nameof(DbAppointment.ProvHyg),nameof(DbAppointment.ProcDescript),nameof(DbAppointment.Note));
		}

		#region Setup
		private static DataSet ShowClinic(DbClinic clinic,IEnumerable<long> specialtyDefNums) {
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(FamilyReads.MakeRows("Clinic",new[] { clinic }));
			//The window has the laboratory's number only while the interface to the medical laboratory is on, and the API answers with it only then
			Add(dataSet,"Beside","MedLabAccountNum","Specialties").Rows.Add(HL7Defs.IsExistingHL7Enabled(0,true) ? clinic.MedLabAccountNum??"" : "",string.Join(",",specialtyDefNums.OrderBy(x => x)));
			return dataSet;
		}

		///<summary>The numbers by clinic: the default ones, which there may be none of, and those of the clinics that the window lists.</summary>
		private static DataSet ShowProvider(DbProvider provider,List<ProviderClinic> listProviderClinics) {
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(FamilyReads.MakeRows("Provider",new[] { provider }));
			HashSet<long> hashSetClinicNums=Clinics.GetForUserod(Security.CurUser).Where(x => !x.IsHidden).Select(x => x.ClinicNum).Append(0).ToHashSet();
			DataTable table=Add(dataSet,"Numbers","ClinicNum","DEANum","StateLicense","StateRxID","StateWhereLicensed","CareCreditMerchantId");
			foreach(ProviderClinic providerClinic in listProviderClinics.Where(x => hashSetClinicNums.Contains(x.ClinicNum))) {
				table.Rows.Add(providerClinic.ClinicNum,providerClinic.DEANum??"",providerClinic.StateLicense??"",providerClinic.StateRxID??"",providerClinic.StateWhereLicensed??"",providerClinic.CareCreditMerchantId??"");
			}
			if(listProviderClinics.All(x => x.ClinicNum!=0)) {
				table.Rows.Add(0L,provider.DEANum??"",provider.StateLicense??"",provider.StateRxID??"",provider.StateWhereLicensed??"","");//as the window does
			}
			return dataSet;
		}

		///<summary>As FormMaintBoard.RefreshData.</summary>
		private static DataSet ShowBoardDirect() {
			DateTime dateToday=MaintAlerts.GetToday();
			List<DbMaintItem> listMaintItems=MaintItems.GetAll(includeHidden:true);
			return ShowBoard(dateToday,MaintWorkDays.GetCalendar(dateToday),listMaintItems,MaintRecords.GetForItems(listMaintItems.Select(x => x.MaintItemNum).ToList()),
				Equipments.GetList(DateTime.MinValue.AddDays(1),DateTime.MaxValue,EnumEquipmentDisplayMode.All,""));
		}

		private static DataSet ShowBoardRouted() {
			(DateTime dateToday,MaintWorkCalendar maintWorkCalendar,List<DbMaintItem> listMaintItems,List<DbMaintRecord> listMaintRecords,List<DbEquipment> listEquipments)=ApiMaintenance.GetBoard();
			return ShowBoard(dateToday,maintWorkCalendar,listMaintItems,listMaintRecords,listEquipments);
		}

		private static DataSet ShowBoard(DateTime dateToday,MaintWorkCalendar maintWorkCalendar,List<DbMaintItem> listMaintItems,List<DbMaintRecord> listMaintRecords,List<DbEquipment> listEquipments) {
			DataSet dataSet=new DataSet();
			Add(dataSet,"Beside","Today").Rows.Add(ToDay(dateToday));
			DataTable table=Add(dataSet,"Items","MaintItemNum","ItemName","Description","Equipment","Serial","Schedule","DateDue","Status","IsNoWorkDay","LastDone","LastBy","UserNumAssigned","UserGroupNumAssigned","IsHidden");
			foreach(MaintBoardRow maintBoardRow in MaintBoard.GetRows(listMaintItems,listMaintRecords,dateToday,maintWorkCalendar)) {
				DbMaintItem maintItem=maintBoardRow.MaintItem;
				DbEquipment? equipment=listEquipments.Find(x => x.EquipmentNum==maintItem.EquipmentNum);
				table.Rows.Add(maintItem.MaintItemNum,maintItem.ItemName,maintItem.Description??"",equipment?.Description??"",equipment?.SerialNumber??"",
					maintItem.ScheduleType+" "+maintItem.IntervalCount+" "+maintItem.IntervalUnit+" "+maintItem.Weekdays+" "+ToDay(maintItem.DateAnchor)+" "+maintItem.LeadDays,ToDay(maintBoardRow.DateDue),maintBoardRow.Status,
					maintBoardRow.IsNoWorkDay,ToDay(maintBoardRow.MaintRecordLast?.DateDone??DateTime.MinValue),maintBoardRow.MaintRecordLast?.UserNum??0,maintItem.UserNumAssigned,maintItem.UserGroupNumAssigned,maintItem.IsHidden);
			}
			return dataSet;
		}
		#endregion Setup
	}
}
