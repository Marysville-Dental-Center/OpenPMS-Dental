// CH-MAIL (docs/specs/clearinghouse-followups.md, section 4): the program's PDF print preview: a PDF the program holds in memory (the claims to
// mail from the OpenPMS API) shown in WebView2's PDF viewer, as the Imaging module shows a PDF, served from memory (ODWebView2.NavigateToPdf) so no
// patient's packet is left on disk. Print shows Windows' print dialog for it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;

namespace OpenPmsDental {
	///<summary>Shows Pdf, set before the window is shown; the bytes are dropped when it closes.</summary>
	public partial class FormPdfPreview:FormODBase {
		///<summary>The PDF to show, in memory.</summary>
		public byte[] Pdf { get; set; }=Array.Empty<byte>();
		///<summary>SP-STMT: whether the user clicked Print (the Billing window then asks whether every statement printed).</summary>
		public bool IsPrintClicked { get; private set; }

		public FormPdfPreview() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormPdfPreview_Load(object sender,EventArgs e) {
			webViewPdf.NavigateToPdf(Pdf);
		}

		private void butPrint_Click(object sender,EventArgs e) {
			IsPrintClicked=true;
			webViewPdf.ShowPrintDialog();
		}

		private void butClose_Click(object sender,EventArgs e) {
			Close();
		}

		private void FormPdfPreview_FormClosed(object sender,FormClosedEventArgs e) {
			//The viewer closes its browser with the window, as the Imaging module's does, and its in-memory page goes with it.
			webViewPdf.Dispose();
			Pdf=Array.Empty<byte>();
		}
	}
}
