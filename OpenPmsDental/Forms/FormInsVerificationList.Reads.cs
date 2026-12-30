// READS-INS, piece 6 (docs/port-notes/READS-INS.md): the Insurance Verification List's part that reads through the OpenPMS API: a list for each of the four grids, of which only the visible one asks; what
// stands beside the list comes with the row.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using InsVerifyWorklistItem=OpenPmsDentalBusiness.Api.InsVerifyWorklistItem;

namespace OpenPmsDental {
	public partial class FormInsVerificationList {
		private readonly Dictionary<GridOD,ApiListWindow<List<InsVerifyGridObject>>> _dictApiLists=new Dictionary<GridOD,ApiListWindow<List<InsVerifyGridObject>>>();
		///<summary>Whoever a row was assigned to since the window opened.</summary>
		private readonly HashSet<long> _hashSetUserNumsAssigned=new HashSet<long>();

		private static long GetInsVerifyNum(InsVerifyGridObject insVerifyGridObject) {
			return (insVerifyGridObject.InsVerifyPat??insVerifyGridObject.InsVerifyPlan)?.InsVerifyNum??0;
		}

		private static string GetUserText(Userod userod) {
			return userod.UserName+(userod.IsHidden ? " (hidden)" : "");
		}

		///<summary>Assignments more than 30 days old go when the window opens. Nobody waits for it: it only tidies. When there were any, the list, which may have come before, is read again.</summary>
		private async void ClearExpiredBehind() {
			try {
				int count=await System.Threading.Tasks.Task.Run(VerifyCalls.ClearExpired);
				if(count>0 && !IsDisposed) {
					ForgetLists();
					FillControls();
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("Insurance Verification List: after the expired assignments were cleared: "+ex.GetType().Name);
			}
		}

		#region The list
		///<summary>A list comes back as it is then: the next time that it is asked for, it is read.</summary>
		private void ForgetLists(GridOD? gridExcept=null) {
			foreach(KeyValuePair<GridOD,ApiListWindow<List<InsVerifyGridObject>>> keyValuePair in _dictApiLists) {
				if(keyValuePair.Key!=gridExcept) {
					keyValuePair.Value.Forget();
				}
			}
		}

		private void AskList(GridOD grid) {
			ForgetLists(gridExcept:grid);
			if(!_dictApiLists.TryGetValue(grid,out ApiListWindow<List<InsVerifyGridObject>>? apiListWindow)) {
				apiListWindow=new ApiListWindow<List<InsVerifyGridObject>>(grid,LayoutManager,"Insurance Verification List",(x,y) => VerifyWorklists.Read(y),x => DrawGrid(grid,x),() => ClearGrid(grid),
					x => GetInsVerifyNum((InsVerifyGridObject)grid.ListGridRows[x].Tag),() => RowsDrawn(grid));
				_dictApiLists.Add(grid,apiListWindow);
			}
			if(!TryGetDays(grid,out VerifyDays verifyDaysStandard,out VerifyDays verifyDaysMedicaid)) {
				apiListWindow.Forget();
				ClearGrid(grid);
				return;
			}
			apiListWindow.Ask(VerifyWorklists.Ask(GetListType(grid),grid==gridPastDue,verifyDaysStandard,verifyDaysMedicaid,_listClinicNumsVerifyClinicsFilter,_listDefNumsVerifyRegionsFilter,
				_defNumVerifyStatusFilter,_userNumVerify,_listCarrierNumsFilter));
		}

		private void ClearGrid(GridOD grid) {
			grid.BeginUpdate();
			grid.ListGridRows.Clear();
			grid.EndUpdate();
			ShowSelected(grid);
		}

		private void RowsDrawn(GridOD grid) {
			ShowSelected(grid);
			int countBefore=_hashSetUserNumsAssigned.Count;
			_hashSetUserNumsAssigned.UnionWith(grid.ListGridRows.SelectMany(x => new[] { ((InsVerifyGridObject)x.Tag).InsVerifyPat,((InsVerifyGridObject)x.Tag).InsVerifyPlan }).Where(x => x!=null && x.UserNum>0)
				.Select(x => x.UserNum));
			if(_hashSetUserNumsAssigned.Count>countBefore) {
				FillUsers();
			}
		}

		///<summary>What stands beside the list, and what its buttons work with, are the row that is chosen now.</summary>
		private void ShowSelected(GridOD grid) {
			if(grid!=gridMain && grid!=gridPastDue) {
				return;
			}
			int index=grid.GetSelectedIndex();
			if(index<0) {
				_insVerifyGridObjectRowSelected=null;
				FillDisplayInfo(null);
				return;
			}
			UpdateSelectedInfo((InsVerifyGridObject)grid.ListGridRows[index].Tag);
		}

		///<summary>All who may work with the list and are not hidden, and whoever a row is assigned to besides, so that no row that is assigned can't be found by its user.</summary>
		private List<Userod> GetUsersToFilter() {
			List<Userod> listUserods=_listUserodsInRegion.FindAll(x => !x.IsHidden);
			listUserods.AddRange(Userods.GetWhere(x => (_hashSetUserNumsAssigned.Contains(x.UserNum) || x.UserNum==_userNumVerify) && !listUserods.Any(y => y.UserNum==x.UserNum)).OrderBy(x => x.UserName));
			return listUserods;
		}
		#endregion The list

		#region The row chosen
		private void FillDisplayInfoFromRow(VerifyWorklistRow verifyWorklistRow) {
			InsVerifyWorklistItem insVerifyWorklistItem=verifyWorklistRow.Item;
			textSubscriberID.Text=insVerifyWorklistItem.SubscriberID;
			if((insVerifyWorklistItem.Subscriber??0)>0) {
				textSubscriberName.Text=verifyWorklistRow.SubscriberName;
				_patientFieldBoxSubscriberBirthdate.Set(verifyWorklistRow.SubscriberBirthdate);
				_patientFieldBoxSubscriberSSN.Set(verifyWorklistRow.SubscriberSSN);
			}
			textInsPlanGroupName.Text=insVerifyWorklistItem.GroupName;
			textInsPlanGroupNumber.Text=insVerifyWorklistItem.GroupNum;
			textInsPlanNote.Text=insVerifyWorklistItem.PlanNote;
			textInsPlanEmployer.Text=insVerifyWorklistItem.EmpName;
			textCarrierName.Text=insVerifyWorklistItem.CarrierName;
			textCarrierPhoneNumber.Text=insVerifyWorklistItem.CarrierPhone;
			_patientFieldBoxPatBirthdate.Set(verifyWorklistRow.Birthdate);
			textInsVerifyReadOnlyNote.Text=(verifyWorklistRow.InsVerifyPat??verifyWorklistRow.InsVerifyPlan).Note;
		}

		///<summary>Edit Insurance Plan reads what it needs by these keys, and says so when one of them is gone.</summary>
		private void OpenInsPlanOfRow(VerifyWorklistRow verifyWorklistRow) {
			InsVerifyWorklistItem insVerifyWorklistItem=verifyWorklistRow.Item;
			long planNum=insVerifyWorklistItem.PlanNum??0;
			InsPlan insPlan=new InsPlan { PlanNum=planNum };
			PatPlan? patPlan=null;
			InsSub? insSub=null;
			if(verifyWorklistRow.InsVerifyPat!=null) {
				insSub=new InsSub { InsSubNum=insVerifyWorklistItem.InsSubNum??0,PlanNum=planNum,Subscriber=insVerifyWorklistItem.Subscriber??0 };
				patPlan=new PatPlan { PatPlanNum=insVerifyWorklistItem.PatPlanNum??0,PatNum=insVerifyWorklistItem.PatNum,InsSubNum=insSub.InsSubNum };
			}
			using IDisposable? saves=GetVisibleList()?.Saves();//what is saved there brings the list
			using FormInsPlan formInsPlan=new FormInsPlan(insPlan,patPlan,insSub);
			formInsPlan.ShowDialog();
			if(formInsPlan.DialogResult==DialogResult.OK) {
				FillControls();
			}
		}

		private ApiListWindow<List<InsVerifyGridObject>>? GetVisibleList() {
			_dictApiLists.TryGetValue(GetVisibleGrid(),out ApiListWindow<List<InsVerifyGridObject>>? apiListWindow);
			return apiListWindow;
		}

		///<summary>Saves; the answer brings the list. After a refusal, which was shown, the list is read again, as somebody else may have been faster. isSeveral: more than one save.</summary>
		private void SaveAndRead(Action actionSave,bool isSeveral=false) {
			ApiListWindow<List<InsVerifyGridObject>>? apiListWindow=GetVisibleList();
			bool isSaved;
			using(apiListWindow?.Saves(isSeveral)) {
				isSaved=InsuranceL.TrySave(actionSave);
			}
			if(!isSaved) {
				apiListWindow?.Forget();
			}
		}
		#endregion The row chosen
	}
}
