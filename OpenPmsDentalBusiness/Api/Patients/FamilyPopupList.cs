// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 4): the pop-ups of a patient's family and super family with the names of the patients, for the window Popups: from the database in three questions, or
// listFamilyPopups.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Clinical;
using DbPopup=OpenPmsDentalBusiness.Popup;

namespace OpenPmsDentalBusiness.Api.PatientsArea {
	public sealed class FamilyPopupList {
		public List<DbPopup> ListPopups { get; }
		///<summary>Those that come up for the patient. The others are of their super family's other patients.</summary>
		public IReadOnlySet<long> PopupNumsForPatient { get; }
		///<summary>By the patient's number, of everybody who has one of them.</summary>
		private readonly Dictionary<long,string> _dictNames;
		private readonly long _patNum;
		private HashSet<long>? _hashSetPatNumsFamily;

		private FamilyPopupList(long patNum,List<DbPopup> listPopups,HashSet<long> popupNumsForPatient,Dictionary<long,string> dictNames,HashSet<long>? hashSetPatNumsFamily) {
			_patNum=patNum;
			ListPopups=listPopups;
			PopupNumsForPatient=popupNumsForPatient;
			_dictNames=dictNames;
			_hashSetPatNumsFamily=hashSetPatNumsFamily;
		}

		///<summary>Whether this build reads it through the API, answered without the API: then the window needs no more of the patient than the number.</summary>
		public static bool IsOn => ApiRouting.IsReadInThisBuild(ApiArea.Patients);

		///<summary>The patient whom one pop-up is for, for the window that edits it. Null when they are gone.</summary>
		public static Patient? GetPatient(long patNum) {
			return IsOn ? Rows.ApiRows.Get<Patient>(patNum) : Patients.GetPat(patNum);
		}

		///<summary>withArchived: also those that were deleted, each as it was last.</summary>
		public static FamilyPopupList Get(Patient patient,bool withArchived) {
			if(ApiRouting.IsReadRouted(ApiArea.Patients)) {
				ApiCall apiCall=new ApiCall(ApiOperations.ListFamilyPopups) { Query=new[] { KeyValuePair.Create("PatNum",patient.PatNum.ToString(System.Globalization.CultureInfo.InvariantCulture)),
					KeyValuePair.Create("WithArchived",withArchived ? "true" : "false") } };
				List<FamilyPopupsItemsItem> listItems=SetupLists.SetupListCalls.Send<FamilyPopups>(apiCall).Value!.Items;
				return new FamilyPopupList(patient.PatNum,listItems.Select(ToPopup).ToList(),listItems.Where(x => x.IsForPatient).Select(x => x.PopupNum??0).ToHashSet(),
					listItems.GroupBy(x => x.PatNum??0).ToDictionary(x => x.Key,x => Patients.GetNameLF(x.First().LName,x.First().FName,x.First().Preferred,x.First().MiddleI)),null);
			}
			HashSet<long> hashSetPatNumsFamily=Patients.GetAllFamilyPatNums(new List<long> { patient.PatNum }).ToHashSet();
			List<DbPopup> listPopups=withArchived ? Popups.GetDeletedForFamily(patient) : Popups.GetForFamily(patient);
			return new FamilyPopupList(patient.PatNum,listPopups,listPopups.Where(x => x.PatNum==patient.PatNum || x.PopupLevel==EnumPopupLevel.SuperFamily
				|| (hashSetPatNumsFamily.Contains(x.PatNum) && x.PopupLevel==EnumPopupLevel.Family)).Select(x => x.PopupNum).ToHashSet(),
				Patients.GetLimForPats(listPopups.Select(x => x.PatNum).Distinct().ToList()).ToDictionary(x => x.PatNum,x => x.GetNameLF()),hashSetPatNumsFamily);
		}

		private static DbPopup ToPopup(FamilyPopupsItemsItem item) {
			return new DbPopup { PopupNum=item.PopupNum??0,PatNum=item.PatNum??0,Description=item.Description??"",PopupLevel=(EnumPopupLevel)ChartRow.ToNumber<EnumPopupLevel>(item.PopupLevel,"PopupLevel"),UserNum=item.UserNum??0,
				DateTimeEntry=PracticeClock.FromApi(item.DateTimeEntry),IsArchived=item.IsArchived??false,PopupNumArchive=item.PopupNumArchive??0,DateTimeDisabled=PracticeClock.FromApi(item.DateTimeDisabled) };
		}

		///<summary>For a pop-up that an automation made: the window adds these itself, and nothing of them is stored.</summary>
		public bool IsInFamily(long patNum) {
			if(patNum==_patNum) {
				return true;
			}
			_hashSetPatNumsFamily??=Patients.GetFamily(_patNum).ListPats.Select(x => x.PatNum).ToHashSet();//read through the API: else they came with the list
			return _hashSetPatNumsFamily.Contains(patNum);
		}

		///<summary>LName, 'Preferred' FName M. "" for a patient who is gone.</summary>
		public string GetName(long patNum) {
			if(!_dictNames.TryGetValue(patNum,out string? name)) {
				_dictNames[patNum]=name=Patients.GetLim(patNum)?.GetNameLF()??"";
			}
			return name;
		}
	}
}
