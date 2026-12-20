// NAMES (docs/specs/record-names.md, section 4): the names of the records one screen shows, read from the practice database in one query a kind
// (never on the UI thread for a screen that may name many). The reads are the program's own (Claims, Patients, ...), as its windows read them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public static class RecordNameReader {
		///<summary>The most records named on one screen; more are left with their numbers (an alert list is at most a few hundred rows).</summary>
		public const int MaxRecords=500;

		///<summary>Reads the names of the records (a record not found is named gone, "a deleted claim"). A kind whose read fails is left out, so its
		///texts keep their numbers; the failure is logged by kind only. Never throws.</summary>
		public static RecordNameBook Read(IEnumerable<(RecordKind kind,long num)> enumerableRecords) {
			RecordNameBook recordNameBook=new RecordNameBook();
			List<(RecordKind kind,long num)> listRecords=enumerableRecords.Where(x => x.num>0).Distinct().Take(MaxRecords).ToList();
			if(listRecords.Count==0) {
				return recordNameBook;
			}
			Dictionary<long,Patient> dictPatients=new Dictionary<long,Patient>();
			//Claims first: a delivery or a mailing is named by its claim, and their patients are read with the rest.
			List<long> listClaimNums=Nums(listRecords,RecordKind.Claim);
			List<Claim> listClaims=Try(RecordKind.Claim,() => Claims.GetClaimsFromClaimNums(listClaimNums))??new List<Claim>();
			List<Appointment> listAppointments=Try(RecordKind.Appointment,() => Appointments.GetMultApts(Nums(listRecords,RecordKind.Appointment)))
				??new List<Appointment>();
			List<Procedure> listProcedures=Try(RecordKind.Procedure,() => Procedures.GetManyProc(Nums(listRecords,RecordKind.Procedure),false))
				??new List<Procedure>();
			List<Task> listTasks=Try(RecordKind.Task,() => Tasks.GetMany(Nums(listRecords,RecordKind.Task)))??new List<Task>();
			List<Payment> listPayments=Try(RecordKind.Payment,() => Payments.GetPayments(Nums(listRecords,RecordKind.Payment)))??new List<Payment>();
			List<long> listPatNums=Nums(listRecords,RecordKind.Patient)
				.Concat(listClaims.Select(x => x.PatNum)).Concat(listAppointments.Select(x => x.PatNum)).Concat(listProcedures.Select(x => x.PatNum))
				.Concat(listPayments.Select(x => x.PatNum)).Where(x => x>0).Distinct().ToList();
			List<Patient>? listPatients=Try(RecordKind.Patient,() => Patients.GetLimForPats(listPatNums,doIncludeClinicNum:true));
			if(listPatients!=null) {
				dictPatients=listPatients.GroupBy(x => x.PatNum).ToDictionary(x => x.Key,x => x.First());
			}
			string GetPatientName(long patNum) {
				return dictPatients.TryGetValue(patNum,out Patient? patient) ? patient.GetNameLF() : "";
			}
			if(listClaims!=null && listClaimNums.Count>0) {
				List<InsPlan> listInsPlans=Try(RecordKind.InsPlan,() => InsPlans.GetPlans(listClaims.Select(x => x.PlanNum).Distinct().ToList()))??new List<InsPlan>();
				foreach(long claimNum in listClaimNums) {
					Claim? claim=listClaims.FirstOrDefault(x => x.ClaimNum==claimNum);
					if(claim==null) {
						recordNameBook.Add(RecordNames.GetGone(RecordKind.Claim,claimNum));
						continue;
					}
					InsPlan? insPlan=listInsPlans.FirstOrDefault(x => x.PlanNum==claim.PlanNum);
					string carrierName=insPlan==null ? "" : Try(RecordKind.Carrier,() => Carriers.GetName(insPlan.CarrierNum))??"";
					recordNameBook.Add(RecordNames.GetClaimName(new ClaimNameFacts { ClaimNum=claim.ClaimNum,PatNum=claim.PatNum,
						PatientName=GetPatientName(claim.PatNum),DateService=claim.DateService,ClaimType=claim.ClaimType??"",CarrierName=carrierName,
						ClaimFee=claim.ClaimFee,ClaimStatus=claim.ClaimStatus??"",DateSent=claim.DateSent,DateReceived=claim.DateReceived }).WithClinic(claim.ClinicNum));
				}
			}
			foreach(long patNum in Nums(listRecords,RecordKind.Patient)) {
				if(listPatients==null) {
					break;
				}
				recordNameBook.Add(dictPatients.ContainsKey(patNum)
					? RecordNames.GetPlainName(RecordKind.Patient,patNum,GetPatientName(patNum),patNum).WithClinic(dictPatients[patNum].ClinicNum)
					: RecordNames.GetGone(RecordKind.Patient,patNum));
			}
			AddEach(recordNameBook,Nums(listRecords,RecordKind.Appointment),RecordKind.Appointment,listAppointments,x => x.AptNum,
				x => RecordNames.GetAppointmentName(x.AptNum,GetPatientName(x.PatNum),x.AptDateTime,x.PatNum).WithClinic(x.ClinicNum));
			AddEach(recordNameBook,Nums(listRecords,RecordKind.Procedure),RecordKind.Procedure,listProcedures,x => x.ProcNum,
				x => RecordNames.GetProcedureName(x.ProcNum,ProcedureCodes.GetStringProcCode(x.CodeNum,doThrowIfMissing:false),Tooth.Display(x.ToothNum),
					Tooth.SurfTidyForDisplay(x.Surf,x.ToothNum),x.ProcDate,GetPatientName(x.PatNum),x.PatNum).WithClinic(x.ClinicNum));
			AddEach(recordNameBook,Nums(listRecords,RecordKind.Task),RecordKind.Task,listTasks,x => x.TaskNum,
				x => RecordNames.GetTaskName(x.TaskNum,x.Descript,x.ObjectType==TaskObjectType.Patient ? x.KeyNum : 0));
			AddEach(recordNameBook,Nums(listRecords,RecordKind.Payment),RecordKind.Payment,listPayments,x => x.PayNum,
				x => RecordNames.GetPaymentName(x.PayNum,GetPatientName(x.PatNum),x.PayAmt,x.PayDate,x.PatNum).WithClinic(x.ClinicNum));
			List<long> listEtransNums=Nums(listRecords,RecordKind.Era);
			if(listEtransNums.Count>0) {
				List<Etrans>? listEtrans=Try(RecordKind.Era,() => Etranss.GetMany(listEtransNums.ToArray()));
				AddEach(recordNameBook,listEtransNums,RecordKind.Era,listEtrans,x => x.EtransNum,
					x => RecordNames.GetEraName(x.EtransNum,x.CarrierNameRaw!="" ? x.CarrierNameRaw : Carriers.GetName(x.CarrierNum),x.DateTimeTrans));
			}
			foreach((RecordKind kind,long num) in listRecords.Where(x => x.kind==RecordKind.Delivery || x.kind==RecordKind.Mailing)) {
				recordNameBook.Add(RecordNames.GetSendingName(kind,num,null));
			}
			AddPlain(recordNameBook,listRecords,RecordKind.TaskList,x => TaskLists.GetOne(x)?.Descript);
			AddPlain(recordNameBook,listRecords,RecordKind.Carrier,x => Carriers.GetCarrier(x)?.CarrierName);
			AddPlain(recordNameBook,listRecords,RecordKind.Provider,x => Providers.GetProv(x)?.Abbr);
			AddPlain(recordNameBook,listRecords,RecordKind.User,x => Userods.GetUser(x)?.UserName);
			AddPlain(recordNameBook,listRecords,RecordKind.Clearinghouse,x => Clearinghouses.GetClearinghouse(x)?.Description);
			AddPlain(recordNameBook,listRecords,RecordKind.InsPlan,x => {
				InsPlan? insPlan=InsPlans.GetPlan(x,null);
				if(insPlan==null) {
					return null;
				}
				string carrier=Carriers.GetName(insPlan.CarrierNum);
				string group=insPlan.GroupName.Trim()=="" ? insPlan.GroupNum.Trim() : insPlan.GroupName.Trim()+(insPlan.GroupNum.Trim()=="" ? "" : " ("+insPlan.GroupNum.Trim()+")");
				return carrier+(group=="" ? "" : ", "+Lans.g("RecordNames","group")+" "+group);
			});
			return recordNameBook;
		}

		///<summary>NAMES-API (record-names.md, section 8): Read, with each record the signed-in user may not see by the permission its window checks,
		///or (NAMES-WITHHELD) in a clinic the user is restricted from, named by its kind alone (RecordNames.HideUnseen), as the OpenPMS API
		///withholds the name of such a record. The screens' reader.</summary>
		public static RecordNameBook ReadAsSeen(IEnumerable<(RecordKind kind,long num)> enumerableRecords) {
			return RecordNames.HideUnseen(Read(enumerableRecords),x => Security.IsAuthorized(x,suppressMessage:true),GetClinicNumsSeen(Security.CurUser));
		}

		///<summary>NAMES-WITHHELD: the clinics whose records the user sees by name (RecordNames.GetClinicNumsSeen); null, no restriction (clinics off,
		///a user not restricted, or no user signed in, whom the permission check already refuses).</summary>
		public static List<long>? GetClinicNumsSeen(Userod? userod) {
			if(userod==null || !PrefC.HasClinicsEnabled || !userod.ClinicIsRestricted || userod.ClinicNum==0) {
				return null;
			}
			return RecordNames.GetClinicNumsSeen(hasClinicsEnabled:true,isClinicRestricted:true,userod.ClinicNum,
				Clinics.GetForUserod(userod).Select(x => x.ClinicNum));
		}

		///<summary>A delivery's or a mailing's name with the claim it sends, when the screen knows the claim (an alert's ActionKeys.ClaimNum); not one
		///the OpenPMS API named.</summary>
		public static void NameSendingByClaim(RecordNameBook recordNameBook,RecordKind recordKind,long num,long claimNum) {
			RecordName? recordNameClaim=recordNameBook.Get(RecordKind.Claim,claimNum);
			if(num>0 && recordNameClaim!=null && recordNameBook.Get(recordKind,num)?.IsNamedByApi!=true) {
				recordNameBook.Add(RecordNames.GetSendingName(recordKind,num,recordNameClaim));
			}
		}

		private static List<long> Nums(List<(RecordKind kind,long num)> listRecords,RecordKind recordKind) {
			return listRecords.Where(x => x.kind==recordKind).Select(x => x.num).ToList();
		}

		private static void AddEach<T>(RecordNameBook recordNameBook,List<long> listNums,RecordKind recordKind,List<T>? listRows,Func<T,long> funcNum,
			Func<T,RecordName> funcName)
		{
			if(listRows==null) {
				return;
			}
			foreach(long num in listNums) {
				T row=listRows.FirstOrDefault(x => funcNum(x)==num);
				if(row==null) {
					recordNameBook.Add(RecordNames.GetGone(recordKind,num));
					continue;
				}
				RecordName? recordName=Try(recordKind,() => funcName(row));
				if(recordName!=null) {
					recordNameBook.Add(recordName);
				}
			}
		}

		private static void AddPlain(RecordNameBook recordNameBook,List<(RecordKind kind,long num)> listRecords,RecordKind recordKind,Func<long,string?> funcName) {
			foreach(long num in Nums(listRecords,recordKind)) {
				bool isRead=true;
				string? name=Try(recordKind,() => {
					string? nameRead=funcName(num);
					isRead=nameRead!=null;
					return nameRead??"";
				});
				if(name==null) {
					continue;//the read failed: the number stays
				}
				recordNameBook.Add(isRead ? RecordNames.GetPlainName(recordKind,num,name) : RecordNames.GetGone(recordKind,num));
			}
		}

		private static T? Try<T>(RecordKind recordKind,Func<T> func) where T:class {
			try {
				return func();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//a name is never worth a failed screen: the number stays, the kind is logged
				Logger.WriteLine("NAMES: the "+RecordNames.GetKindWord(recordKind)+" names could not be read: "+ex.GetType().Name,"RecordNames");
				return null;
			}
		}
	}
}
