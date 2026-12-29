// READS-RD6 (docs/port-notes/READS-RD6.md, part 2): a claim's form through the OpenPMS API, which fills it; the program draws it as it always has, the pictures first. Off in this build, where the window
// reads the database and fills the form itself. A blank form stays as it is: there is nothing to fill.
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
using OpenPmsDentalBusiness.Api.ClaimsArea;

namespace OpenPmsDental {
	public partial class FormClaimPrint {
		///<summary>The claim's date of service, for the entry in the security log. Set by the caller, who shows the claim.</summary>
		public DateTime DateService;
		///<summary>Null: the window fills the form itself, or has not got it yet.</summary>
		private ClaimFormFilledIn? _claimFormFilledIn;
		private ScreenLoadNotice? _screenLoadNoticeReads;
		private ScreenNoticePanel? _screenNoticePanelReads;

		private bool IsFilledByApi => !DoPrintBlank && ClaimReads.IsOn();

		#region Several claims
		///<summary>The forms of several claims that are printed one after the other, in one question, before the first; each is given to SetFilledIn. Empty when they are not read this way. False: it was said why,
		///and nothing is printed.</summary>
		public static bool TryReadAll(IEnumerable<long> claimNums,out Dictionary<long,ClaimFormFilledIn> dictionaryFilled) {
			dictionaryFilled=new Dictionary<long,ClaimFormFilledIn>();
			if(!ClaimReads.IsOn()) {
				return true;
			}
			try {
				dictionaryFilled=ClaimFormFills.Read(claimNums);
				return true;
			}
			catch(ApiException ex) {
				ShowFailure(ex);
				return false;
			}
		}

		///<summary>After ClaimNum is set.</summary>
		public void SetFilledIn(Dictionary<long,ClaimFormFilledIn> dictionaryFilled) {
			dictionaryFilled.TryGetValue(ClaimNum,out _claimFormFilledIn);
		}

		private static void ShowFailure(ApiException apiException) {
			ApiLog.Write(apiException.ToLogLine());
			MessageBox.Show(Lan.g(nameof(FormClaimPrint),"The claim form cannot be printed now.")+"\r\n"+ClaimsAreaRouted.GetUserText(apiException));
		}
		#endregion Several claims

		#region Print
		///<summary>For PrintImmediate. False: it was said why.</summary>
		private bool Reads_FillToPrint() {
			if(_claimFormFilledIn==null || _claimFormFilledIn.ClaimNum!=ClaimNum) {
				if(!TryReadAll(new[] { ClaimNum },out Dictionary<long,ClaimFormFilledIn> dictionaryFilled)) {
					return false;
				}
				_claimFormFilledIn=dictionaryFilled[ClaimNum];
			}
			if(_claimFormFilledIn.TextRefused!="") {
				MessageBox.Show(_claimFormFilledIn.TextRefused);
				return false;
			}
			ClaimFormCur=_claimFormFilledIn.Form;
			return true;
		}

		///<summary>False: the window fills it itself.</summary>
		private bool Reads_TakePage() {
			if(!IsFilledByApi || _claimFormFilledIn==null) {
				return false;
			}
			_totalPages=_claimFormFilledIn.ListPages.Count;
			_stringArrayDisplay=_claimFormFilledIn.ListPages[_pagesPrinted];
			return true;
		}

		///<summary>The places of the form's items, in the order in which they are drawn.</summary>
		private int[] GetDrawingOrder() {
			IEnumerable<int> places=Enumerable.Range(0,ClaimFormCur.Items.Count);
			//the OpenPMS API draws the pictures first on the paper that it mails: no text is under one
			return (IsFilledByApi ? places.OrderBy(x => ClaimFormCur.Items[x].ImageFileName=="" ? 1 : 0) : places).ToArray();
		}

		///<summary>The paper is out. The security log first: the lines of the claim's receipt come with the mark.</summary>
		private void Reads_LogAndMark() {
			ClaimFormFills.LogOutput(ClaimNum,ClaimFormOutput.PrintedFromPreview);
			ClaimPrintJob claimPrintJob=new ClaimPrintJob();//the paper is out: what is not marked is said
			WasSent=claimPrintJob.Mark(ClaimNum);
			_=ClaimPrintL.FollowAsync(claimPrintJob,this);
		}

		#endregion Print

		#region The window
		///<summary>Shows the form as soon as it is there. What is printed from this window is what it shows.</summary>
		private async void Reads_Open() {
			try {
				butPrint.Enabled=false;
				_screenNoticePanelReads=new ScreenNoticePanel(LayoutManager,_ => PanelClient.ClientRectangle) { Bounds=PanelClient.ClientRectangle,Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right };
				LayoutManager.Add(_screenNoticePanelReads,PanelClient);
				_screenLoadNoticeReads=new ScreenLoadNotice(TimeProvider.System,x => BeginInvoke(x),(kind,text) => _screenNoticePanelReads.SetNotice(kind,text),
					Lan.g(this,"Loading..."));
				FormClosed+=(sender,e) => _screenLoadNoticeReads.Dispose();
				_screenLoadNoticeReads.Tell(ScreenLoadState.Loading,"");
				long claimNum=ClaimNum;
				ClaimFormFilledIn claimFormFilledIn=await System.Threading.Tasks.Task.Run(() => ClaimFormFills.Read(new[] { claimNum })[claimNum]);
				if(IsDisposed || !Visible) {
					return;//closed meanwhile
				}
				_screenLoadNoticeReads.Tell(ScreenLoadState.Shown,"");
				if(claimFormFilledIn.TextRefused!="") {
					Reads_SayRefused(claimFormFilledIn.TextRefused);
					return;
				}
				_claimFormFilledIn=claimFormFilledIn;
				ClaimFormCur=claimFormFilledIn.Form;
				butPrint.Enabled=true;
				ShowPreview();
			}
			catch(ApiException ex) {
				ApiLog.Write(ex.ToLogLine());
				if(!IsDisposed) {
					_screenLoadNoticeReads!.Tell(ScreenLoadState.Failed,Lan.g(this,"The claim form cannot be shown now.")+"\r\n"+ex.Message+"\r\n\r\n"
						+Lan.g(this,"Close this window and open it again to try once more."));
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				FriendlyException.Show(Lan.g(this,"The claim form could not be shown."),ex);
			}
		}

		private void Reads_SayRefused(string text) {
			MessageBox.Show(this,text);
			DialogResult=DialogResult.Cancel;
		}

		#endregion The window
	}
}
