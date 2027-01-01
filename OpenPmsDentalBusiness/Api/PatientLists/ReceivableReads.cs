// API-READS, RD-2 (docs/port-notes/READS-RECALLS.md, sections 8 and 9): the accounts of the A/R Manager (listReceivableAccounts) and the patients of the Patient Status Setter (listPatientsForStatus) through
// the OpenPMS API: what is asked, and the answers made into what the windows work with today.
// By the switch of the area (ApiRouting.AreasReadInThisBuild).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Email;
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace OpenPmsDentalBusiness.Api.PatientLists {
	public static class ReceivableReads {
		///<summary>listClinicNums: empty for all.</summary>
		public static List<(string name,string? value)> OfAccounts(IReadOnlyList<long> listClinicNums) => ListAnswers.Without(("ClinicNums",ListAnswers.ToText(listClinicNums)));

		///<summary>The accounts as Patients.GetAgingList and SetDateBalBegan give them, in the API's order. Birth date and address are not in it: PatAging.IsAdult and HasAddress say what the agency needs.</summary>
		public static List<PatAging> ReadAccounts(JsonObject jsonObject) {
			return ListAnswers.Read<ReceivableAccounts>(ApiOperations.ListReceivableAccounts,jsonObject).Items.Select(x => new PatAging {
				PatNum=x.PatNum,Guarantor=x.PatNum,PatName=Patients.GetNameLF(x.LName,x.FName,x.Preferred,x.MiddleI),ClinicNum=x.ClinicNum??0,PriProv=x.PriProv??0,BillingType=x.BillingType??0,
				Bal_0_30=(double)x.Bal030,Bal_31_60=(double)x.Bal3160,Bal_61_90=(double)x.Bal6190,BalOver90=(double)x.BalOver90,BalTotal=(double)x.BalTotal,InsEst=(double)x.InsEst,
				AmountDue=(double)(x.BalTotal-x.InsEst),PayPlanDue=(double)x.PayPlanDue,DateLastPay=ListAnswers.ToDate(x.DateLastPay),DateLastProc=ListAnswers.ToDate(x.DateLastProc),
				DateBalBegan=ListAnswers.ToDate(x.DateBalBegan),HasInsPending=x.HasInsPending,HasUnreceivedClaimSaid=x.HasUnreceivedClaim,HasUnsentProcs=x.HasUnsentProcs,IsAdultSaid=x.IsAdult,HasAddressSaid=x.HasAddress,ListTsiLogs=MakeLogs(x) }).ToList();
		}

		///<summary>The messages that the window looks for, the newest first: the last one, the last that changed the status, the last suspension, and the last placement with its service.</summary>
		private static List<TsiTransLog> MakeLogs(ReceivableAccount receivableAccount) {
			List<TsiTransLog> listTsiTransLogs=new List<TsiTransLog>();
			void Add(string? transType,DateTimeOffset? dateTime) {
				if(!Enum.TryParse(transType,out TsiTransType tsiTransType) || dateTime==null) {
					return;
				}
				DateTime dateTimeTrans=PracticeClock.FromApi(dateTime);
				if(!listTsiTransLogs.Any(x => x.TransType==tsiTransType && x.TransDateTime==dateTimeTrans)) {
					listTsiTransLogs.Add(new TsiTransLog { PatNum=receivableAccount.PatNum,TransType=tsiTransType,TransDateTime=dateTimeTrans });
				}
			}
			Add(receivableAccount.LastTransType,receivableAccount.LastTransDateTime);
			Add(receivableAccount.LastStatusType,receivableAccount.LastStatusDateTime);
			Add(nameof(TsiTransType.SS),receivableAccount.DateTimeSuspended);
			if(Enum.TryParse(receivableAccount.ServiceType,out TsiServiceType tsiServiceType)) {
				TsiTransLog? tsiTransLogPlacement=listTsiTransLogs.Find(x => x.TransType==TsiTransType.PL);
				if(tsiTransLogPlacement==null) {//something came after it: only its service is known
					tsiTransLogPlacement=new TsiTransLog { PatNum=receivableAccount.PatNum,TransType=TsiTransType.PL };
					listTsiTransLogs.Add(tsiTransLogPlacement);
				}
				tsiTransLogPlacement.ServiceType=tsiServiceType;
			}
			return listTsiTransLogs.OrderByDescending(x => x.TransDateTime).ToList();//the last message stays the first of those of one moment
		}

		///<summary>As Patients.GetPatsToChangeStatus is asked. listClinicNums: empty for all.</summary>
		public static List<(string name,string? value)> OfPatientsForStatus(PatientStatus patientStatus,DateTime dateSince,bool isWithoutTreatmentPlanned,bool isWithoutCompleted,bool isWithoutAppointments,
			IReadOnlyList<long> listClinicNums)
		{
			List<string> listWithout=new List<string>();
			if(isWithoutTreatmentPlanned) {
				listWithout.Add("TreatmentPlanned");
			}
			if(isWithoutCompleted) {
				listWithout.Add("Completed");
			}
			if(isWithoutAppointments) {
				listWithout.Add("Appointments");
			}
			return ListAnswers.Without(("PatStatus",patientStatus.ToString()),("Since",ListAnswers.ToText(dateSince)),("Without",string.Join(",",listWithout)),("ClinicNums",ListAnswers.ToText(listClinicNums)));
		}

		///<summary>Number, status, names, clinic, and the birth date where the user may see it, as Patients.GetPatsToChangeStatus fills them; merged patients are left out by the API.</summary>
		public static List<DbPatient> ReadPatientsForStatus(JsonObject jsonObject) {
			return ListAnswers.Read<PatientsForStatus>(ApiOperations.ListPatientsForStatus,jsonObject).Items.Select(x => new DbPatient { PatNum=x.PatNum,LName=x.LName,FName=x.FName,MiddleI=x.MiddleI,Preferred="",
				PatStatus=ApiEmail.ParseEnum(x.PatStatus,PatientStatus.Patient),Birthdate=ListAnswers.ToDate(x.Birthdate),ClinicNum=x.ClinicNum??0 }).ToList();
		}
	}
}
