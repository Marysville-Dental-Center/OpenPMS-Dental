// MA-ROUTE-PAT (docs/specs/api-patients.md, section 3.11): the tools that change many patients, through the OpenPMS API: the Patient Status tool, the
// providers' and clinics' patients, the A/R Manager's families and the phone numbers. Each answers when it is done; the tools that go provider by provider or
// clinic by clinic make a request for each, so their progress shows as before.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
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

		///<summary>Gives each patient of the provider the provider they saw most, and returns those changed.</summary>
		public static List<long> ReassignPrimaryProviders(long provNumFrom) {
			return PatientCalls.Post<PatientProviderChanges>(ApiOperations.ReassignPrimaryProviders,new ReassignPrimaryProvidersRequest { From=new List<long> { provNumFrom },Run=true },
				timeout:PatientCalls.TimeoutMany).Patients.Select(x => x.PatNum).ToList();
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

		public static void ReformatPhoneNumbers() {
			PatientCalls.Post<PhoneNumbersReformatted>(ApiOperations.ReformatPhoneNumbers,timeout:PatientCalls.TimeoutMany);
		}

		public static void RebuildPhoneIndex() {
			PatientCalls.Post<ApiEmpty>(ApiOperations.RebuildPatientPhoneIndex,timeout:PatientCalls.TimeoutMany);
		}
	}
}
