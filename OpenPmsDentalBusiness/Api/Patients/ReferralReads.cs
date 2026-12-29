// READS-EDITPAT (docs/port-notes/READS-EDITPAT.md; docs/specs/api-reads.md, section 15): what the referral windows open with, each in one piece: from the database as before, or from answers of the OpenPMS API
// (getReferralWhole with listRecordUses, and getPatientReferrals). The windows fill their fields and lists from it by the same code either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbCommlog=OpenPmsDentalBusiness.Commlog;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbProcedure=OpenPmsDentalBusiness.Procedure;
using DbRefAttach=OpenPmsDentalBusiness.RefAttach;
using DbReferral=OpenPmsDentalBusiness.Referral;
using DbReferralClinicLink=OpenPmsDentalBusiness.ReferralClinicLink;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	///<summary>What Edit Referral shows of a source, and beside it.</summary>
	public sealed class ReferralEditParts {
		///<summary>Null: it is the opener's, or a new one.</summary>
		public DbReferral? Referral { get; private set; }
		///<summary>For a new source that is a patient: who it is. Null for any other.</summary>
		public DbPatient? PatientOfNew { get; private set; }
		public List<long> ListClinicNums { get; private set; }=new List<long>();
		///<summary>Who was sent to the source: each name once, with the number of times behind it when there are several.</summary>
		public List<string> ListPatientsTo { get; private set; }=new List<string>();
		///<summary>Who came from it.</summary>
		public List<string> ListPatientsFrom { get; private set; }=new List<string>();
		///<summary>Empty also for a user who may not read them.</summary>
		public List<DbCommlog> ListCommlogs { get; private set; }=new List<DbCommlog>();

		private ReferralEditParts() {
		}

		///<summary>As the window always read it.</summary>
		public static ReferralEditParts FromDatabase(DbReferral referral,bool isNew,bool isCommRead) {
			(List<string> listTo,List<string> listFrom)=RefAttaches.GetPatsToAndFrom(referral.ReferralNum);
			return new ReferralEditParts {
				PatientOfNew=isNew && referral.PatNum>0 ? Patients.GetFamily(referral.PatNum).GetPatient(referral.PatNum) : null,
				ListClinicNums=ReferralClinicLinks.GetAllForReferral(referral.ReferralNum).Select(x => x.ClinicNum).ToList(),
				ListPatientsTo=CountNames(listTo),
				ListPatientsFrom=CountNames(listFrom),
				ListCommlogs=isCommRead && !isNew ? Commlogs.GetForReferral(referral.ReferralNum) : new List<DbCommlog>(),
			};
		}

		private static List<string> CountNames(List<string> listNames) {
			return listNames.Distinct().Select(x => MakeLine(x,listNames.Count(y => y==x))).ToList();
		}

		private static string MakeLine(string name,int times) {
			return times==1 ? name : name+" ("+times.ToString(CultureInfo.CurrentCulture)+")";
		}

		///<summary>For a source that is not saved yet: nobody uses it and it has nothing. patient: who it is, null for somebody else.</summary>
		public static ReferralEditParts OfNew(DbPatient? patient) {
			return new ReferralEditParts { PatientOfNew=patient };
		}

		///<summary>Throws ApiException (invalid_answer) when a part is missing or cannot be read.</summary>
		public static ReferralEditParts FromAnswer(JsonObject jsonObject,Dictionary<string,RecordUsesUsesItem> dictUses) {
			string operationId=ApiOperations.GetReferralWhole.OperationId;
			JsonNode GetPart(string part) {
				return jsonObject[part]??throw ApiRowValues.MakeInvalidAnswer(operationId,part);//missing is not empty
			}
			List<string> GetLines(string use) {
				return RecordUseReads.GetPatients(dictUses,use).Select(x => MakeLine(x.LName+", "+x.FName,x.Times)).ToList();
			}
			return new ReferralEditParts {
				Referral=FamilyAnswers.ReadRow<DbReferral>(GetPart("Referral"),operationId),
				ListClinicNums=FamilyAnswers.ReadPart<List<long>>(GetPart("ClinicNums"),operationId,"ClinicNums"),
				ListPatientsTo=GetLines("ReferredTo"),
				ListPatientsFrom=GetLines("ReferredFrom"),
				ListCommlogs=ReadCommlogs(jsonObject),
			};
		}

		public static List<DbCommlog> ReadCommlogs(JsonObject jsonObject) {
			string operationId=ApiOperations.GetReferralWhole.OperationId;
			return FamilyAnswers.ReadRows<DbCommlog>(jsonObject["Commlogs"]??throw ApiRowValues.MakeInvalidAnswer(operationId,"Commlogs"),operationId);
		}
	}

	///<summary>What the list of a patient's referrals shows, and what a new row of it takes from the patient.</summary>
	public sealed class PatientReferralsParts {
		private readonly long _patNum;
		private readonly bool _isFromAnswer;
		private Dictionary<long,DbProcedure> _dictProcedures=new Dictionary<long,DbProcedure>();
		private List<PatientReferralsSlipsItem> _listSlips=new List<PatientReferralsSlipsItem>();
		private long _priProv;
		private long _provNumLastVisit;

		///<summary>In their order, without those whose source is gone.</summary>
		public List<DbRefAttach> ListRefAttaches { get; private set; }=new List<DbRefAttach>();

		private PatientReferralsParts(long patNum,bool isFromAnswer) {
			_patNum=patNum;
			_isFromAnswer=isFromAnswer;
		}

		///<summary>The rows alone, as before; the rest is read when it is asked for.</summary>
		public static PatientReferralsParts FromDatabase(long patNum) {
			return new PatientReferralsParts(patNum,isFromAnswer:false) { ListRefAttaches=RefAttaches.RefreshFiltered(patNum,true,0) };
		}

		///<summary>For Edit Referral Attachment opened by itself: without the rows.</summary>
		public static PatientReferralsParts OfDatabase(long patNum) {
			return new PatientReferralsParts(patNum,isFromAnswer:false);
		}

		///<summary>Throws ApiException (invalid_answer) when a part is missing or cannot be read.</summary>
		public static PatientReferralsParts FromAnswer(long patNum,JsonObject jsonObject) {
			string operationId=ApiOperations.GetPatientReferrals.OperationId;
			if(!jsonObject.ContainsKey("PriProv") || !jsonObject.ContainsKey("LastVisitProvNum")) {
				throw ApiRowValues.MakeInvalidAnswer(operationId,"the providers");
			}
			return new PatientReferralsParts(patNum,isFromAnswer:true) {
				ListRefAttaches=FamilyAnswers.ReadRows<DbRefAttach>(jsonObject["RefAttaches"]??throw ApiRowValues.MakeInvalidAnswer(operationId,"RefAttaches"),operationId),
				_dictProcedures=FamilyAnswers.ReadPart<List<PatientReferralsProceduresItem>>(jsonObject["Procedures"],operationId,"Procedures").ToDictionary(x => x.ProcNum,
					x => new DbProcedure { ProcNum=x.ProcNum,PatNum=patNum,CodeNum=x.CodeNum,Surf=x.Surf,ToothNum=x.ToothNum,ToothRange=x.ToothRange,UnitQty=x.UnitQty }),
				_listSlips=FamilyAnswers.ReadPart<List<PatientReferralsSlipsItem>>(jsonObject["Slips"],operationId,"Slips"),
				_priProv=SetupListsApi.GetLong(jsonObject["PriProv"]),
				_provNumLastVisit=SetupListsApi.GetLong(jsonObject["LastVisitProvNum"]),
			};
		}

		///<summary>"" for no procedure. One that is gone is described as before, by a procedure without a code.</summary>
		public string GetProcDescription(long procNum) {
			if(procNum==0) {
				return "";
			}
			DbProcedure? procedure=_isFromAnswer ? _dictProcedures.GetValueOrDefault(procNum) : Procedures.GetOneProc(procNum,false);
			return Procedures.GetDescription(procedure??new DbProcedure());
		}

		///<summary>The slips that name the source, the oldest first. Read from the API they are only number and date: the window that opens one reads it (Sheets.GetSheet).</summary>
		public List<Sheet> GetSlips(long referralNum) {
			if(!_isFromAnswer) {
				return Sheets.GetReferralSlips(_patNum,referralNum);
			}
			return _listSlips.Where(x => x.ReferralNum==referralNum).Select(x => new Sheet { SheetNum=x.SheetNum,PatNum=_patNum,SheetType=SheetTypeEnum.ReferralSlip,
				DateTimeSheet=PracticeClock.FromApi(x.DateTimeSheet) }).ToList();
		}

		///<summary>Who refers the patient to somebody: the user when they are a provider, else the provider of the last visit, else the patient's own.</summary>
		public long GetProvNumReferring() {
			if(Security.CurUser.ProvNum!=0) {
				return Security.CurUser.ProvNum;
			}
			long provNumLastVisit=_isFromAnswer ? _provNumLastVisit : Appointments.GetProvNumFromLastApptForPat(_patNum);
			if(provNumLastVisit!=0) {
				return provNumLastVisit;
			}
			return _isFromAnswer ? Patients.GetProvNum(new DbPatient { PatNum=_patNum,PriProv=_priProv }) : Patients.GetProvNum(_patNum);
		}
	}

	///<summary>The questions. Each throws ApiException.</summary>
	public static class ReferralReads {
		///<summary>Whether the referral windows read through the API: with Edit Patient, whose windows they are.</summary>
		public static bool IsOn() {
			return PatientEditReads.IsOn();
		}

		#region Edit Referral
		public static async Task<ReferralEditParts> ReadAsync(long referralNum,CancellationToken cancellationToken) {
			Task<JsonObject> taskWhole=ReadWholeAsync(referralNum,isBackground:false,cancellationToken);
			Task<Dictionary<string,RecordUsesUsesItem>> taskUses=System.Threading.Tasks.Task.Run(() => RecordUseReads.GetAll("Referral",referralNum),cancellationToken);
			await System.Threading.Tasks.Task.WhenAll(taskWhole,taskUses).ConfigureAwait(false);
			return ReferralEditParts.FromAnswer(await taskWhole.ConfigureAwait(false),await taskUses.ConfigureAwait(false));
		}

		///<summary>For a new source: the patient whom it is made of, null for one that is no patient.</summary>
		public static async Task<ReferralEditParts> ReadNewAsync(long patNum,CancellationToken cancellationToken) {
			ApiResponse<JsonObject> apiResponse=await SetupListCalls.GetSession().SendAsync<JsonObject>(new ApiCall(ApiRowTables.Get<DbPatient>().Get!) { PathValues=SetupListCalls.Path("PatNum",patNum),
				CancellationToken=cancellationToken }).ConfigureAwait(false);
			return ReferralEditParts.OfNew(FamilyAnswers.ReadRow<DbPatient>(apiResponse.Value!,ApiOperations.GetPatient.OperationId));
		}

		///<summary>The entries alone, after the window that adds or changes one.</summary>
		public static async Task<List<DbCommlog>> ReadCommlogsAsync(long referralNum,CancellationToken cancellationToken) {
			return ReferralEditParts.ReadCommlogs(await ReadWholeAsync(referralNum,isBackground:true,cancellationToken).ConfigureAwait(false));
		}

		private static async Task<JsonObject> ReadWholeAsync(long referralNum,bool isBackground,CancellationToken cancellationToken) {
			return (await SetupListCalls.GetSession().SendAsync<JsonObject>(new ApiCall(ApiOperations.GetReferralWhole) { PathValues=SetupListCalls.Path("ReferralNum",referralNum),
				IsBackground=isBackground,CancellationToken=cancellationToken }).ConfigureAwait(false)).Value!;
		}
		#endregion Edit Referral

		#region A patient's referrals
		public static async Task<PatientReferralsParts> ReadOfPatientAsync(long patNum,bool isBackground,CancellationToken cancellationToken) {
			ApiResponse<JsonObject> apiResponse=await SetupListCalls.GetSession().SendAsync<JsonObject>(new ApiCall(ApiOperations.GetPatientReferrals) {
				PathValues=SetupListCalls.Path("PatNum",patNum),IsBackground=isBackground,CancellationToken=cancellationToken }).ConfigureAwait(false);
			return PatientReferralsParts.FromAnswer(patNum,apiResponse.Value!);
		}
		#endregion A patient's referrals

		#region Select Referral
		///<summary>The clinics of all sources.</summary>
		public static Task<List<DbReferralClinicLink>> ReadClinicLinksAsync(CancellationToken cancellationToken) {
			return System.Threading.Tasks.Task.Run(() => ApiRows.List<DbReferralClinicLink>(),cancellationToken);
		}
		#endregion Select Referral
	}
}
