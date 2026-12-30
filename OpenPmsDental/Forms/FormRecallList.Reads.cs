// READS-RECALLS, sections 1 to 3 (docs/port-notes/READS-RECALLS.md): the three tabs of the Recall List read through the OpenPMS API: each asked for in the background, in all its pages, and not drawn anew under
// the hands of who works it down. Off in this build, where the database answers; the rows are drawn by the same code either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.RecallsArea;

namespace OpenPmsDental {
	public partial class FormRecallList {
		private ApiListWindow<DataTable>? _apiListRecalls;
		private ApiListWindow<List<Recalls.RecallRecent>>? _apiListReminders;
		private ApiListWindow<DataTable>? _apiListReact;

		private static bool IsReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.Recalls);

		#region The lists
		private void Reads_AskRecalls() {
			_apiListRecalls??=new ApiListWindow<DataTable>(gridRecalls,LayoutManager,"The Recall List",(x,y) => OpenPmsDentalBusiness.Api.AppointmentsArea.AppointmentLists.ReadRecalls(y,x.Has("GroupByFamily")),
				ShowRecalls,() => ShowRecalls(Recalls.MakeRecallListTable()),x => ((PatRowTag)gridRecalls.ListGridRows[x].Tag).PriKeyNum,SetFamilyColors);
			_apiListRecalls.Ask(RecallListQuestions.AskRecalls(new RecallListFilter { DateFrom=datePickerRecalls.GetDateTimeFrom(),DateTo=datePickerRecalls.GetDateTimeTo(true),
				DoGroupFamilies=checkGroupFamiliesRecalls.Checked,ProvNum=comboProviderRecalls.GetSelectedProvNum(),ClinicNum=ApiListWindow.GetClinicNum(comboClinicRecalls),SiteNum=GetSiteNumRecalls(),
				Sort=comboSortRecalls.GetSelected<RecallListSort>(),ShowReminders=comboShowReminders.GetSelected<RecallListShowNumberReminders>(),DoShowReminded=checkIncludeReminded.Checked,
				IsConflictingTypesOnly=checkShowConflictingTypes.Checked,
				RecallTypeNums=comboRecallTypes.IsAllSelected ? Array.Empty<long>() : comboRecallTypes.GetListSelected<OpenPmsDentalBusiness.RecallType>().Select(x => x.RecallTypeNum).ToArray() }));
		}

		private void Reads_AskReminders() {
			_apiListReminders??=new ApiListWindow<List<Recalls.RecallRecent>>(gridReminders,LayoutManager,"The Recall List's reminders",(x,y) => RecallListReads.ReadReminders(y),
				ShowReminders,() => ShowReminders(new List<Recalls.RecallRecent>()),x => x);//a reminder has no number of its own, and nothing is done with the one chosen
			_apiListReminders.Ask(RecallListQuestions.AskReminders(datePickerRemind.GetDateTimeFrom(),datePickerRemind.GetDateTimeTo(true),comboClinicRemind.ListClinicNumsToShow));
		}

		private void Reads_AskReactivations() {
			_apiListReact??=new ApiListWindow<DataTable>(gridReactivations,LayoutManager,"The Reactivation List",(x,y) => RecallListReads.ReadReactivations(y,x.Has("GroupByFamily")),
				ShowReactivations,() => ShowReactivations(new DataTable()),x => ((PatRowTag)gridReactivations.ListGridRows[x].Tag).PatNum,SetFamilyColors);
			_apiListReact.Ask(RecallListQuestions.AskReactivations(new ReactivationListFilter { DateSince=datePickerReact.GetDateTimeTo(true),DateStop=datePickerReact.GetDateTimeFrom(),
				DoGroupFamilies=checkGroupFamiliesReact.Checked,DoShowDoNotContact=checkShowDoNotContact.Checked,IsInactiveIncluded=!checkExcludeInactive.Checked,ProvNum=comboProviderReact.GetSelectedProvNum(),
				ClinicNum=ApiListWindow.GetClinicNum(comboClinicReact),SiteNum=GetSiteNumReact(),BillingType=comboBillingTypes.GetSelectedDefNum(),Sort=comboSortReact.GetSelected<ReactivationListSort>(),
				ShowContacts=comboShowReactivate.GetSelected<RecallListShowNumberReminders>() },PrefC.GetInt(PrefName.ReactivationCountContactMax)));
		}

		///<summary>For Refresh, and when a row turned out to be gone: the next fill reads in any case.</summary>
		private void Reads_Forget() {
			if(IsRecallGridSelected()) {
				_apiListRecalls?.Forget();
			}
			else if(IsReactivationGridSelected()) {
				_apiListReact?.Forget();
			}
			else {
				_apiListReminders?.Forget();
			}
		}

		///<summary>Says so, and answers true, while the rows of this tab are not there.</summary>
		private bool Reads_SayIfLoading() {
			return (IsRecallGridSelected() ? _apiListRecalls?.SayIfLoading() : IsReactivationGridSelected() ? _apiListReact?.SayIfLoading() : _apiListReminders?.SayIfLoading())==true;
		}

		///<summary>For the whole of a handler that saves: the save's answer brings the list of this tab once. Null when the database is read.</summary>
		private IDisposable? Reads_BeginSaves() {
			return IsRecallGridSelected() ? _apiListRecalls?.Saves(isSeveral:true) : IsReactivationGridSelected() ? _apiListReact?.Saves(isSeveral:true) : null;
		}
		#endregion The lists

		#region What is asked when it is needed
		///<summary>Fills _tableAddress for the rows chosen, in the order in which the grid shows them. False, having said why, when it cannot be read.</summary>
		private bool TryFillAddrTable() {
			if(!IsReadThroughApi) {
				GetAddrTable();
				return true;
			}
			List<PatRowTag> listPatRowTags=_grid.SelectedTags<PatRowTag>();
			bool isRecalls=IsRecallGridSelected();
			bool isGrouped=DoGroupFamilies();
			return ApiListWindow.TryRead(this,() => _tableAddress=isRecalls ? RecallListReads.GetRecallAddresses(listPatRowTags.Select(x => x.PriKeyNum).ToList(),isGrouped)
				: RecallListReads.GetReactivationAddresses(listPatRowTags.Select(x => x.PatNum).ToList(),isGrouped));
		}

		///<summary>The clinic of the recall's patient, null for none: the row has it.</summary>
		private Clinic? GetClinicOfRecall(long recallNum) {
			if(!IsReadThroughApi) {
				return Clinics.GetClinicForRecall(recallNum);
			}
			PatRowTag? patRowTag=gridRecalls.ListGridRows.Select(x => x.Tag as PatRowTag).FirstOrDefault(x => x?.PriKeyNum==recallNum);
			return PrefC.HasClinicsEnabled && patRowTag!=null && patRowTag.ClinicNum!=0 ? Clinics.GetClinic(patRowTag.ClinicNum) : null;
		}

		///<summary>Null, having said why, when it cannot be read.</summary>
		private bool? HasRecallCommlogToday(long patNum) {
			if(!IsReadThroughApi) {
				return Commlogs.Refresh(patNum).Any(x => x.CommDateTime.Date==DateTime.Today && x.CommType==Commlogs.GetTypeAuto(CommItemTypeAuto.RECALL));
			}
			bool hasCommlog=false;
			return ApiListWindow.TryRead(this,() => hasCommlog=RecallListReads.HasRecallCommlogToday(patNum)) ? hasCommlog : (bool?)null;
		}
		#endregion What is asked when it is needed
	}
}
