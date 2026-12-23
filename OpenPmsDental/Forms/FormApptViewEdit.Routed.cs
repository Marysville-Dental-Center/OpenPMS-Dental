// MA-ROUTE-APPT (docs/specs/api-appointments.md, 4.13): Edit Appointment View once it is saved through the OpenPMS API: the view with its rows in one request. A new
// view is stored by Save, so Cancel has nothing to delete, of a copy neither.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace OpenPmsDental {
	public partial class FormApptViewEdit {
		///<summary>As it was loaded; null for a view that is not stored.</summary>
		private ApptView _apptViewOld;
		private List<ApptViewItem> _listApptViewItemsOld;

		private void Routed_KeepLoaded() {
			_apptViewOld=ApptViewCur.ApptViewNum==0 ? null : ApptViewCur.Copy();
			_listApptViewItemsOld=_listApptViewItems.Select(x => x.Clone()).ToList();
		}

		///<summary>The rows of the view copied, as rows of the copy that are not stored.</summary>
		private List<ApptViewItem> Routed_GetItemsCopied() {
			List<ApptViewItem> listApptViewItems=ApptViewItems.GetWhere(x => x.ApptViewNum==ApptViewNumCopied && !x.IsMobile).Select(x => x.Clone()).ToList();
			listApptViewItems.ForEach(x => {
				x.ApptViewItemNum=0;
				x.ApptViewNum=0;
			});
			return listApptViewItems;
		}

		///<summary>Whether it is gone.</summary>
		private bool Routed_Delete() {
			if(ApptViewCur.ApptViewNum==0) {
				return true;
			}
			return AppointmentL.TrySave(this,() => ApptViews.Delete(ApptViewCur));
		}

		///<summary>What the direct save writes, in its order. The times and the width were read and checked by the caller.</summary>
		private bool Routed_Save(int widthOpMinimum,TimeSpan timeScroll,TimeSpan timeBefore,TimeSpan timeAfter) {
			List<ApptViewItem> listApptViewItems=new List<ApptViewItem>();
			for(int i=0;i<_listOpNums.Count;i++) {
				if(listOps.SelectedIndices.Contains(i)) {
					listApptViewItems.Add(new ApptViewItem { OpNum=_listOpNums[i] });
				}
			}
			for(int i=0;i<_listProviders.Count;i++) {
				if(listProv.SelectedIndices.Contains(i)) {
					listApptViewItems.Add(new ApptViewItem { ProvNum=_listProviders[i].ProvNum });
				}
			}
			//A row's place is its place among those sent for its area.
			listApptViewItems.AddRange(_listApptViewItemsDisplayedMain);
			listApptViewItems.AddRange(_listApptViewItemsDisplayedUR);
			listApptViewItems.AddRange(_listApptViewItemsDisplayedLR);
			ApptView apptViewShown=ApptViewCur.Copy();//the list behind the window shows this object: a refusal gives it its values back
			ApptViewCur.StackBehavUR=(ApptViewStackBehavior)listStackUR.SelectedIndex;
			ApptViewCur.StackBehavLR=(ApptViewStackBehavior)listStackLR.SelectedIndex;
			ApptViewCur.WaitingRmName=listWaitingRmNameFormat.GetSelected<EnumWaitingRmName>();
			ApptViewCur.Description=textDescription.Text;
			ApptViewCur.RowsPerIncr=PIn.Byte(textRowsPerIncr.Text);
			ApptViewCur.WidthOpMinimum=widthOpMinimum;
			ApptViewCur.ApptTimeScrollStart=timeScroll;
			ApptViewCur.IsScrollStartDynamic=checkDynamicScroll.Checked;
			ApptViewCur.IsApptBubblesDisabled=checkApptBubblesDisabled.Checked;
			ApptViewCur.OnlyScheduledProvs=checkOnlyScheduledProvs.Checked;
			ApptViewCur.OnlyScheduledProvDays=checkOnlyScheduledProvDays.Checked;
			ApptViewCur.ShowMirroredAppts=checkShowMirroredAppts.Checked;
			ApptViewCur.OnlySchedBeforeTime=timeBefore;
			ApptViewCur.OnlySchedAfterTime=timeAfter;
			ApptViewCur.ClinicNum=PrefC.HasClinicsEnabled ? comboClinic.ClinicNumSelected : 0;//0 is all clinics
			bool isSaved=AppointmentL.TrySave(this,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				if(ApptViewNumCopied!=0) {
					AppointmentSetupSaves.SaveCopy(ApptViewCur,listApptViewItems,ApptViewNumCopied);
					return;
				}
				AppointmentSetupSaves.SaveView(ApptViewCur,listApptViewItems,_apptViewOld,_listApptViewItemsOld);
			},ApptViewCur,apptViewShown);
			if(!isSaved) {
				return false;
			}
			if(ApptViewCur.ClinicNum!=apptViewShown.ClinicNum && ComputerPrefs.LocalComputer.ApptViewNum==ApptViewCur.ApptViewNum) {//moved away from this computer's clinic
				ComputerPrefs.LocalComputer.ApptViewNum=0;
				ComputerPrefs.Update(ComputerPrefs.LocalComputer);
				UserodApptViews.InsertOrUpdate(Security.CurUser.UserNum,apptViewShown.ClinicNum,0);
			}
			return true;
		}
	}
}
