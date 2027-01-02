// Money of an ERA that is on no claim keeps the ERA open (docs/specs/era-typed-before.md). Staff who will not enter it call the ERA finished here; who did, when and with how much is shown, and can be taken back. Only with an
// OpenPMS API that keeps it (feature TypedPayments).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public partial class FormEtrans835Edit {
		private UI.Button? _butFinished;
		private System.Windows.Forms.Label? _labelFinished;

		private decimal GetOnNoClaimOfApi() {
			return EraTypedBefore.GetSumOnNoClaimOfApi(_x835!);
		}

		private string GetTextFinished() {
			EraFinished? eraFinished=_eraRead!.Finished;
			if(eraFinished!=null) {
				return string.Format(Lan.g(this,"{0} marked this ERA as finished on {1}, with {2} on no claim."),Userods.GetName(eraFinished.UserNum),PracticeClock.FromApi(eraFinished.DateTime).ToShortDateString(),
					eraFinished.NotEnteredPaid?.ToString("F")??Lan.g(this,"money"));
			}
			return _eraRead.MayBeFinished ? string.Format(Lan.g(this,"{0} of this ERA is on no claim. It stays open until that is entered, or until somebody clicks Mark as Finished."),GetOnNoClaimOfApi().ToString("F")) : "";
		}

		///<summary>A strip above the claims, and the button beside Delete. Neither is there when nothing is on no claim.</summary>
		private void ShowFinished() {
			string text=GetTextFinished();
			if(_labelFinished!=null && _labelFinished.Text!=text) {
				int top=_labelFinished.Top;
				_labelFinished.Dispose();//leaves the window too
				_labelFinished=null;
				LayoutManager.Move(gridClaimDetails,new System.Drawing.Rectangle(gridClaimDetails.Left,top,gridClaimDetails.Width,gridClaimDetails.Bottom-top));
			}
			_labelFinished??=NoticeStrip.Show(LayoutManager,gridClaimDetails,"labelFinished",text);
			if(_butFinished==null) {
				if(text=="") {
					return;
				}
				_butFinished=new UI.Button { Name="butFinished",Font=butDelete.Font,Anchor=butDelete.Anchor,Bounds=new System.Drawing.Rectangle(butDelete.Right+LayoutManager.Scale(6),butDelete.Top,LayoutManager.Scale(125),butDelete.Height) };
				_butFinished.Click+=butFinished_Click;
				LayoutManager.Add(_butFinished,butDelete.Parent);
			}
			_butFinished.Text=_eraRead!.Finished!=null ? Lan.g(this,"Not Finished") : Lan.g(this,"Mark as Finished");
			_butFinished.Visible=text!="";
		}

		private void butFinished_Click(object? sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.InsPayCreate)) {
				return;
			}
			bool isFinished=_eraRead!.Finished==null;
			string question=isFinished ? string.Format(Lan.g(this,"{0} of this ERA is on no claim. Mark the ERA as finished without it?"),GetOnNoClaimOfApi().ToString("F"))
				: Lan.g(this,"The ERA will be open again, until the rest is entered. Continue?");
			if(MessageBox.Show(this,question,"",MessageBoxButtons.YesNo,MessageBoxIcon.None,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) {
				return;
			}
			long etransNum=EtransCur.EtransNum;
			try {
				if(!ClaimL.RunWaiting(Lan.g(this,"Saving..."),false,null,() => ApiClaims.SetEraFinished(etransNum,isFinished))) {
					return;
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("ERA: marking etrans "+etransNum.ToString(System.Globalization.CultureInfo.InvariantCulture)+" as finished, or not, was refused: "+ex.ToLogLine());
				MessageBox.Show(this,ClaimsAreaRouted.GetUserText(ex));
			}
			RefreshFromDb();//also after a refusal: the ERA is another than the one shown
		}
	}
}
