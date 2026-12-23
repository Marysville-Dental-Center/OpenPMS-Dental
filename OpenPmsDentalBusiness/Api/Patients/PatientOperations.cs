// MA-ROUTE-PAT (docs/specs/api-patients.md, section 5): the operations the patients area calls, which the server must list all before the area is served, and its
// feature.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	public static class PatientOperations {
		///<summary>Where the capabilities list the area's feature, which says that the API does every write of it.</summary>
		public const string ResourcePath="/patients";
		public const string FeaturePatientsArea="PatientsArea";

		///<summary>The area's plain rows (tools/api-client/rows.txt).</summary>
		public static IReadOnlyList<ApiRowTable> Tables { get; }=new[] { ApiRowTables.Get<PatField>(),ApiRowTables.Get<PatRestriction>(),ApiRowTables.Get<EhrPatient>(),
			ApiRowTables.Get<Employer>(),ApiRowTables.Get<PayorType>(),ApiRowTables.Get<Question>(),ApiRowTables.Get<FormPat>(),ApiRowTables.Get<Reactivation>(),
			ApiRowTables.Get<RefAttach>(),ApiRowTables.Get<Popup>(),ApiRowTables.Get<PatientNote>(),ApiRowTables.Get<Referral>(),ApiRowTables.Get<Patient>() };//a relationship is saved with Edit Patient

		public static IReadOnlyList<string> OperationIds => new[] {
			//One patient
			ApiOperations.GetPatientEdit,ApiOperations.SavePatientEdit,ApiOperations.StartPatient,ApiOperations.CancelNewPatient,ApiOperations.CreatePatient,
			ApiOperations.EnsurePatientImageFolder,ApiOperations.SetPatientTrophyFolder,ApiOperations.SetPatientStatus,ApiOperations.SetPatientNoteFamilyFinancial,ApiOperations.GetOrthoChartLock,ApiOperations.SetOrthoChartLock,
			ApiOperations.ReplacePatientRaces,ApiOperations.ListPatRestrictions,ApiOperations.SetPaySimpleCustomer,ApiOperations.DeletePaySimpleCustomer,
			//Families
			ApiOperations.DeletePatient,ApiOperations.SetPatientGuarantor,ApiOperations.MovePatient,ApiOperations.AddToSuperFamily,ApiOperations.RemoveFromSuperFamily,
			ApiOperations.DisbandSuperFamily,ApiOperations.CreatePatientClone,ApiOperations.SyncPatientClones,ApiOperations.BreakPatientClones,ApiOperations.AddFamily,
			//Many patients
			ApiOperations.SetPatientStatuses,ApiOperations.SetFamilyBillingType,ApiOperations.RestrictFamilySchedules,ApiOperations.MovePatientsToProvider,
			ApiOperations.ReassignPrimaryProviders,ApiOperations.MovePatientsToClinic,ApiOperations.ReformatPhoneNumbers,ApiOperations.RebuildPatientPhoneIndex,
			//What is kept beside them
			ApiOperations.CreateReferral,ApiOperations.MergeReferrals,ApiOperations.MoveRefAttach,ApiOperations.FindOrCreateEmployer,ApiOperations.CombineEmployers,
			ApiOperations.SetReactivationStatus,
			//Imports, maintenance and masked numbers
			ApiOperations.ImportPatientForm,ApiOperations.RunPatientsMaintenanceCheck,ApiOperations.LogPatientFieldView,
		}.Concat(Tables.SelectMany(x => x.GetOperations()))
			.Select(x => x.OperationId).Distinct().ToArray();
	}
}
