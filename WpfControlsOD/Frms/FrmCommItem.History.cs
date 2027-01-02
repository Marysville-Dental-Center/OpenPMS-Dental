// PARITY-WEB (docs/specs/parity-web.md, section 8): the earlier texts of a commlog, which the server keeps with each change: read in the background, and the History button
// only when there are some. An earlier version opens in the same window, to read only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public partial class FrmCommItem {
		private List<CommlogHist> _listCommlogHists=new List<CommlogHist>();

		///<summary>Not read (an older server, or nothing answers): no button, and the entry is as usable as ever.</summary>
		private async void History_Read() {
			long commlogNum=_commlog.CommlogNum;
			try {
				_listCommlogHists=await System.Threading.Tasks.Task.Run(() => CommlogHists.GetAllForCommlog(commlogNum));
				butCommlogHist.Visible=_listCommlogHists.Count>0;
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//an async void method lets nothing through
				ApiLog.Write("PARITY-WEB: the earlier texts of a commlog were not read: "+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
			}
		}

		///<summary>Save would have put the earlier text over the one of today. The signature isn't shown: whether it was made on a Topaz pad isn't told.</summary>
		private void History_MakeReadOnly() {
			Text=Lans.g(this,"Communication Item - Earlier Text");
			butSave.Visible=false;
			butSave.IsEnabled=false;
			butDelete.Visible=false;
			butAutoNote.Visible=false;
			butEditAutoNote.Visible=false;
			butClearNote.Visible=false;
			signatureBoxWrapper.Visibility=System.Windows.Visibility.Collapsed;
			textNote.ReadOnly=true;
			textDateTime.ReadOnly=true;
			listType.IsEnabled=false;
			listMode.IsEnabled=false;
			listSentOrReceived.IsEnabled=false;
		}

		private void butCommlogHist_Click(object? sender,EventArgs e) {
			FrmCommItemHistory frmCommItemHistory=new FrmCommItemHistory(_listCommlogHists);
			frmCommItemHistory.ShowDialog();
		}
	}
}
