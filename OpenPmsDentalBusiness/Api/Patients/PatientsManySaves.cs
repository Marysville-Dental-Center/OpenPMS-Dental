// MA-ROUTE-PAT (docs/specs/api-patients.md, section 3.11): the tools that change many patients, through the OpenPMS API: the Patient Status tool, the
// providers' and clinics' patients, the A/R Manager's families and the phone numbers. Each answers when it is done; the tools that go provider by provider or
// clinic by clinic make a request for each, so their progress shows as before.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	public static class PatientsManySaves {
		///<summary>The most patients one setPatientStatuses takes.</summary>
		public const int StatusesMax=10000;

		///<summary>Gives the patients the status, one after the other. The answer: who was changed, and who was not and why (email_taken, patient_merged,
		///status_changed). A patient in neither had the status already.</summary>
		public static (HashSet<long> hashSetChanged,Dictionary<long,string> dictRefused) SetStatuses(IEnumerable<long> enumerablePatNums,PatientStatus patientStatusBefore,
			PatientStatus patientStatusTo)
		{
			HashSet<long> hashSetChanged=new HashSet<long>();
			Dictionary<long,string> dictRefused=new Dictionary<long,string>();
			foreach(long[] arrayPatNums in enumerablePatNums.Distinct().Chunk(StatusesMax)) {
				PatientStatusesResult patientStatusesResult=PatientCalls.Post<PatientStatusesResult>(ApiOperations.SetPatientStatuses,new SetPatientStatusesRequest {
					PatNums=arrayPatNums.ToList(),StatusBefore=patientStatusBefore.ToString(),PatStatus=patientStatusTo.ToString() },timeout:PatientCalls.TimeoutMany);
				hashSetChanged.UnionWith(patientStatusesResult.PatNums);
				patientStatusesResult.Refused.ForEach(x => dictRefused[x.PatNum]=x.Code);
			}
			return (hashSetChanged,dictRefused);
		}

		///<summary>provNumTo 0: none, for the secondary provider only.</summary>
		public static void MoveToProvider(long provNumFrom,long provNumTo,bool isPrimary) {
			PatientCalls.Post<PatientsChanged>(ApiOperations.MovePatientsToProvider,new MovePatientsToProviderRequest { From=new List<long> { provNumFrom },
				To=SetupListCalls.ToKey(provNumTo),Kind=isPrimary ? "Primary" : "Secondary" },timeout:PatientCalls.TimeoutMany,
				nullField:provNumTo==0 ? nameof(MovePatientsToProviderRequest.To) : "");
		}

		///<summary>READS-SETUP: who would get another primary provider, of all patients of these providers: those they have, and the one they saw most. Nothing is changed.</summary>
		public static List<(long patNum,long provNumOld,long provNumNew)> FindProviderChanges(IEnumerable<long> enumerableProvNums) {
			return PatientCalls.Post<PatientProviderChanges>(ApiOperations.ReassignPrimaryProviders,new ReassignPrimaryProvidersRequest { Run=false,From=enumerableProvNums.ToList() },
				timeout:PatientCalls.TimeoutMany).Patients.Select(x => (x.PatNum,x.PriProv,x.SeenMost)).ToList();
		}

		///<summary>Gives the patients staff were shown the provider they saw most, and returns those changed: a patient whose provider was changed since keeps it. One call for each
		///patient, as the program did it, so a cancel stops between two (OperationCanceledException); what went before stays.</summary>
		public static List<long> ReassignPrimaryProviders(List<(long patNum,long provNumOld,long provNumNew)> listChanges,CancellationToken cancellationToken) {
			List<long> listPatNums=new List<long>();
			foreach((long patNum,long provNumOld,long provNumNew) in listChanges) {
				cancellationToken.ThrowIfCancellationRequested();
				listPatNums.AddRange(PatientCalls.Post<PatientProviderChanges>(ApiOperations.ReassignPrimaryProviders,new ReassignPrimaryProvidersRequest { Run=true,
					From=new List<long> { provNumOld },
					Patients=new List<ReassignPrimaryProvidersRequestPatientsItem> { new ReassignPrimaryProvidersRequestPatientsItem { PatNum=patNum,PriProv=provNumOld,SeenMost=provNumNew } } },
					timeout:PatientCalls.TimeoutMany).Patients.Select(x => x.PatNum));
			}
			return listPatNums;
		}

		public static void MoveToClinic(long clinicNumFrom,long clinicNumTo) {
			PatientCalls.Post<PatientsChanged>(ApiOperations.MovePatientsToClinic,new MovePatientsToClinicRequest { From=new List<long> { clinicNumFrom },To=clinicNumTo },
				timeout:PatientCalls.TimeoutMany);
		}

		///<summary>The family's billing type because its account was marked, in the A/R Manager, as excluded from the collection agency or not.</summary>
		public static void SetFamilyBillingType(long guarantor,long billingType,bool isExcluded) {
			PatientCalls.PostPat<PatientsChanged>(ApiOperations.SetFamilyBillingType,guarantor,new SetFamilyBillingTypeRequest { BillingType=billingType,
				Reason=isExcluded ? "MarkedExcluded" : "MarkedNotExcluded" });
		}

		///<summary>The API changes only a number that is nothing but ten digits, or eleven with a 1 before them (TelephoneNumbers.ReFormat). Server 1.0.0 also changes one from abroad, and one with words after it.</summary>
		public const string FeatureWholeNumbersOnly="WholeNumbersOnly";
		///<summary>Tests only: answers in place of the capabilities.</summary>
		public static Func<bool>? FuncIsWholeNumbersOnlyOverride { get; set; }

		///<summary>Why this server may not write the phone numbers in the usual form; "" when it may.</summary>
		public static string GetProblemOfReformat() {
			return GetProblemOfReformat(ApiConnection.GetCapabilities());
		}

		public static string GetProblemOfReformat(SystemCapabilities? systemCapabilities) {
			bool isServed=FuncIsWholeNumbersOnlyOverride!=null ? FuncIsWholeNumbersOnlyOverride()
				: systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,ApiOperations.ReformatPhoneNumbers.PathTemplate,FeatureWholeNumbersOnly);
			return isServed ? "" : "This version of the OpenPMS API also changes numbers from abroad and numbers with a note. Nothing was changed. Update the OpenPMS API.";
		}

		///<summary>Throws ApiException, with nothing sent, where GetProblemOfReformat says why.</summary>
		public static void ReformatPhoneNumbers() {
			string problem=GetProblemOfReformat();
			if(problem!="") {
				throw new ApiException(ApiOperations.ReformatPhoneNumbers.OperationId,0,"not_served","",problem);
			}
			PatientCalls.Post<PhoneNumbersReformatted>(ApiOperations.ReformatPhoneNumbers,timeout:PatientCalls.TimeoutMany);
		}

		public static void RebuildPhoneIndex() {
			PatientCalls.Post<ApiEmpty>(ApiOperations.RebuildPatientPhoneIndex,timeout:PatientCalls.TimeoutMany);
		}
	}
}
