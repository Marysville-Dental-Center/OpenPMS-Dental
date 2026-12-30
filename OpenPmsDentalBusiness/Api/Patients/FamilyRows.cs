// PLAIN-READS (docs/port-notes/PLAIN-READS.md): what the Family module's windows ask beside the module's own answer: guardians, a super family, and who was merged into whom, here through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbGuardian=OpenPmsDentalBusiness.Guardian;
using DbInsPending=OpenPmsDentalBusiness.InsPending;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbPatientLink=OpenPmsDentalBusiness.PatientLink;
using DbPatRestriction=OpenPmsDentalBusiness.PatRestriction;
using DbPayorType=OpenPmsDentalBusiness.PayorType;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	///<summary>Each method throws ApiException when the API refuses or does not answer.</summary>
	public static class FamilyRows {
		///<summary>Not inside PatientCalls.KeepDirect: a save that writes the tables itself works on the database's rows.</summary>
		public static bool IsOn() {
			return !PatientCalls.IsKeptDirect && ApiRouting.IsReadRouted(ApiArea.Patients);
		}

		///<summary>Of one dependant, by their relationship.</summary>
		public static List<DbGuardian> GetGuardians(long patNumChild) {
			return patNumChild<=0 ? new List<DbGuardian>() : ApiRows.List(new GuardianFilter { PatNumChild=patNumChild }).OrderBy(x => x.Relationship).ThenBy(x => x.GuardianNum).ToList();
		}

		///<summary>Everybody of the super family, without deleted ones, whom the API's list leaves out.</summary>
		public static List<DbPatient> GetSuperFamily(long superFamily) {
			return superFamily<=0 ? new List<DbPatient>() : ApiRows.List(new PatientFilter { SuperFamily=superFamily }).FindAll(x => x.PatStatus!=PatientStatus.Deleted).OrderBy(x => x.PatNum).ToList();
		}

		///<summary>By the day from which each is right.</summary>
		public static List<DbPayorType> GetPayorTypes(long patNum) {
			return patNum<=0 ? new List<DbPayorType>() : ApiRows.List(new PayorTypeFilter { PatNum=patNum }).OrderBy(x => x.DateStart).ThenBy(x => x.PayorTypeNum).ToList();
		}

		public static List<DbPatRestriction> GetRestrictions(long patNum) {
			return patNum<=0 ? new List<DbPatRestriction>() : ApiRows.List(new PatRestrictionFilter { PatNum=patNum });
		}

		///<summary>By patient and ordinal.</summary>
		public static List<DbInsPending> GetInsPendings(IReadOnlyCollection<long> collectionPatNums) {
			List<long> listPatNums=collectionPatNums.Where(x => x>0).Distinct().ToList();
			return listPatNums.Count==0 ? new List<DbInsPending>() : ApiRows.List(new InsPendingFilter { PatNums=listPatNums }).OrderBy(x => x.PatNum).ThenBy(x => x.Ordinal).ThenBy(x => x.InsPendingNum).ToList();
		}

		///<summary>Everybody, deleted ones too, to find an enrollment file's members by name and birth date. Several questions for a large practice. Null when this user may not see birth dates: nobody would be found, and
		///the import would make each member a new patient.</summary>
		public static List<DbPatient>? GetEverybodyForImport() {
			if(!Security.IsAuthorized(EnumPermType.PatientDOBView,true)) {
				return null;
			}
			return ApiRows.List(new PatientFilter()).Concat(ApiRows.List(new PatientFilter { PatStatus=PatientStatus.Deleted })).GroupBy(x => x.PatNum).Select(x => x.First()).ToList();
		}

		///<summary>Into whom these patients were merged, as links from them, for PatientLinks.WasPatientMerged. A merge archives the chart it is made from, so of several patients only the archived ones are asked
		///for. PatNumTo is 0 when nobody is left to switch to.</summary>
		public static List<DbPatientLink> GetMergeLinks(IReadOnlyCollection<long> collectionPatNums) {
			List<long> listPatNums=collectionPatNums.Where(x => x>0).Distinct().ToList();
			if(listPatNums.Count>1) {
				listPatNums=PatientRows.GetMany(listPatNums).Where(x => x.PatStatus==PatientStatus.Archived).Select(x => x.PatNum).ToList();
			}
			List<DbPatientLink> listPatientLinks=new List<DbPatientLink>();
			foreach(long patNum in listPatNums) {
				PatientMergedInto patientMergedInto=SetupListCalls.Send<PatientMergedInto>(new ApiCall(ApiOperations.GetPatientMergedInto) { PathValues=SetupListCalls.Path("PatNum",patNum) }).Value!;
				if(!patientMergedInto.IsMerged) {
					continue;
				}
				List<long> listInto=patientMergedInto.Into.Select(x => x.PatNum).DefaultIfEmpty(0).ToList();
				listPatientLinks.AddRange(listInto.Select(x => new DbPatientLink { PatNumFrom=patNum,PatNumTo=x,LinkType=PatientLinkType.Merge }));
			}
			return listPatientLinks;
		}
	}
}
