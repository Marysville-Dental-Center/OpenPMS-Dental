// READS-PAYMENTS, piece P1 (docs/port-notes/READS-PAYMENTS.md, section 10): Select Adjustment read through the OpenPMS API, in the background: the patient's adjustments that no payment split is on and that
// are on no payment plan. Off in this build, where the database is read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDental {
	public partial class FormAdjustmentPicker {
		///<summary>False: not read this way.</summary>
		private bool Reads_Open() {
			if(!ApiRouting.IsReadInThisBuild(ApiArea.Ledger) || _listAdjustments!=null) {
				return false;
			}
			Reads_Load();
			return true;
		}

		private async void Reads_Load() {
			try {
				butOK.Enabled=false;
				ScreenNoticePanel screenNoticePanel=new ScreenNoticePanel(LayoutManager,_ => gridMain.Bounds) { Anchor=gridMain.Anchor };
				LayoutManager.Add(screenNoticePanel,gridMain.Parent!);
				using ScreenLoadNotice screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,x => BeginInvoke(x),screenNoticePanel.SetNotice,Lan.g(this,"Loading..."));
				screenLoadNotice.Tell(ScreenLoadState.Loading);
				(List<Adjustment>? listAdjustments,string textFailed)=await LedgerL.TryReadAsync(() => ApiRows.List(new AdjustmentUnattachedFilter(_patNum)));
				if(IsDisposed || DialogResult!=DialogResult.None) {
					return;
				}
				if(listAdjustments==null) {
					screenLoadNotice.Tell(ScreenLoadState.Failed,Lan.g(this,"The adjustments cannot be shown now.")+"\r\n"+textFailed+"\r\n\r\n"+Lan.g(this,"Close this window and try again in a moment."));
					return;
				}
				_listAdjustments=listAdjustments.OrderBy(x => x.AdjDate).ThenBy(x => x.AdjNum).ToList();
				butOK.Enabled=true;
				FillGrid();
				screenLoadNotice.Tell(ScreenLoadState.Shown);
			}
			catch(Exception ex) {
				FriendlyException.Show(Lan.g(this,"The adjustments cannot be shown now."),ex);
			}
		}
	}
}
