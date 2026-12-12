// CH-PAYERCARRIER (docs/specs/consistency-fixes.md, section 2; docs/port-notes/CH-PAYERCARRIER.md): Edit Carrier's line under Send
// Electronically while the OpenPMS API is the dental clearinghouse and this computer has an API address: claims sent electronically go to the API,
// which sends each one as the payer's channel order says; Payer... opens Edit Payer for the payer that serves the carrier, read off the UI thread
// after Load (listClearinghousePayers by CarrierNum), or the line says no payer serves it yet. Otherwise the line and its button are hidden and
// the rows under them move up. Send Electronically itself is unchanged (linked, not merged). The logic is in OpenPmsApiCarrierPayer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDental {
	public partial class FormCarrierEdit {
		///<summary>Opened from Edit Payer's Edit Carrier...: Payer... is not offered (that payer's window is open under this one).</summary>
		public bool IsOpenedFromPayer { get; set; }
		///<summary>The payer that serves the carrier, as read; null until read.</summary>
		private CarrierPayer? _carrierPayer;
		private ClearinghouseApiClient? _clearinghouseApiClientPayer;
		private ApiEventRefresh<long,CarrierPayer>? _apiEventRefreshPayer;

		private ClearinghouseApiClient PayerLine_GetClient() {
			_clearinghouseApiClientPayer??=OpenPmsApiClaimsToSend.CreateClient();
			return _clearinghouseApiClientPayer;
		}

		///<summary>At the end of Load: the line while the API is the dental clearinghouse, its payer read off the UI thread; otherwise hidden.</summary>
		private void PayerLine_Init() {
			if(!OpenPmsApiCarrierPayer.IsLineShown()) {
				PayerLine_Hide();
				return;
			}
			if(IsNew || CarrierCur.CarrierNum==0) {
				PayerLine_Show(CarrierPayer.ForNewCarrier());
				return;
			}
			PayerLine_Show(null);
			if(IsOpenedFromPayer) {
				return;
			}
			ClearinghouseApiClient clearinghouseApiClient=PayerLine_GetClient();
			_apiEventRefreshPayer=new ApiEventRefresh<long,CarrierPayer>("Edit Carrier's payer",x => OpenPmsApiCarrierPayer.Find(clearinghouseApiClient,x),
				(x,carrierPayer) => PayerLine_Show(carrierPayer),x => BeginInvoke(x));
			_apiEventRefreshPayer.Request(CarrierCur.CarrierNum);
			FormClosed+=(sender,e) => {
				_apiEventRefreshPayer?.Dispose();
				_apiEventRefreshPayer=null;
			};
		}

		///<summary>On the UI thread: the line's text and Payer... for the payer as read (null: not read yet; the gallery passes its states here).</summary>
		private void PayerLine_Show(CarrierPayer? carrierPayer) {
			if(IsDisposed) {
				return;
			}
			_carrierPayer=carrierPayer;
			labelPayerLine.Text=OpenPmsApiCarrierPayer.GetLineText(carrierPayer,x => Lan.g(this,x));
			butPayer.Visible=!IsOpenedFromPayer && OpenPmsApiCarrierPayer.IsPayerButtonShown(carrierPayer);
		}

		///<summary>No API as the dental clearinghouse: the line and Payer... hidden, the rows under them moved up by their height, the window as
		///much shorter (Save and Delete are anchored to its bottom).</summary>
		private void PayerLine_Hide() {
			labelPayerLine.Visible=false;
			butPayer.Visible=false;
			int shift=comboCobSendPaidByInsAt.Top-labelPayerLine.Top;
			if(shift<=0) {
				return;
			}
			foreach(Control control in labelPayerLine.Parent.Controls) {
				if(control.Top<comboCobSendPaidByInsAt.Top || control.Anchor.HasFlag(AnchorStyles.Bottom)) {
					continue;
				}
				LayoutManager.MoveLocation(control,new Point(control.Left,control.Top-shift));
			}
			Height-=shift;
		}

		///<summary>Payer...: Edit Payer for the carrier's payer, read again first when it was not read (in a progress window); when none serves it, the
		///line says so.</summary>
		private void butPayer_Click(object? sender,EventArgs e) {
			if(_carrierPayer==null || !_carrierPayer.IsRead) {
				CarrierPayer? carrierPayerRead=null;
				long carrierNum=CarrierCur.CarrierNum;
				ClearinghouseApiClient clearinghouseApiClient=PayerLine_GetClient();
				ProgressWin progressWin=new ProgressWin();
				progressWin.StartingMessage=Lan.g(this,"Reading the carrier's payer from the OpenPMS API...");
				progressWin.ActionMain=() => {
					carrierPayerRead=OpenPmsApiCarrierPayer.Find(clearinghouseApiClient,carrierNum);
				};
				progressWin.ShowDialog();
				if(carrierPayerRead==null) {
					return;
				}
				if(!carrierPayerRead.IsRead) {
					MessageBox.Show(this,carrierPayerRead.Message);//the API's words
					return;
				}
				PayerLine_Show(carrierPayerRead);
			}
			if(_carrierPayer==null || _carrierPayer.PayerNum==0) {
				return;
			}
			using FormClearinghousePayerEdit formClearinghousePayerEdit=new FormClearinghousePayerEdit();
			formClearinghousePayerEdit.PayerNum=_carrierPayer.PayerNum;
			formClearinghousePayerEdit.IsOpenedFromCarrier=true;
			formClearinghousePayerEdit.ShowDialog(this);
		}
	}
}
