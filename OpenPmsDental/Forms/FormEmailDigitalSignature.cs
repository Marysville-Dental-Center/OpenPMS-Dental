using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormEmailDigitalSignature:FormODBase {

		private X509Certificate2 _x509Certificate2;
		private bool _isTrusted;
		///<summary>OS-EMAIL: the message's smime.p7s attachment the signature came from, which the OpenPMS API reads the certificate from to trust it.
		///0 when not known (the address is then trusted by its published certificate).</summary>
		public long EmailAttachNum;

		public FormEmailDigitalSignature(X509Certificate2 x509Certificate2) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_x509Certificate2=x509Certificate2;
		}

		private void FormEmailDigitalSignature_Load(object sender,EventArgs e) {
			string signedByAddress=EmailCertificates.GetCertSubjectName(_x509Certificate2);
			textSignedBy.Text=signedByAddress;
			textCertificateAuthority.Text=_x509Certificate2.IssuerName.Name;
			textValidFrom.Text=_x509Certificate2.NotBefore.ToShortDateString()+" to "+_x509Certificate2.NotAfter.ToShortDateString();
			textThumbprint.Text=_x509Certificate2.Thumbprint;
			textVersion.Text=_x509Certificate2.Version.ToString();
			try {
				_isTrusted=(EmailMessages.GetReceiverUntrustedCount(signedByAddress)==-1);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//the signature is shown all the same
				butTrust.Visible=false;
				textTrustStatus.Text=Lan.g(this,"Not known");
				textTrustExplanation.Text=Lan.g(this,"Whether the signer is trusted could not be read")+": "+ex.Message;
				return;
			}
			if(_isTrusted) {
				butTrust.Visible=false;
				textTrustStatus.Text=Lan.g(this,"Trusted");
				textTrustExplanation.Text=Lan.g(this,"Encrypted email and EHR Direct messaging are currently enabled for the signer.");
			}
			else {
				butTrust.Visible=true;
				textTrustStatus.Text=Lan.g(this,"Untrusted or invalid");
				textTrustExplanation.Text=Lan.g(this,"Encrypted email and EHR Direct messaging will not work until this digital signature is trusted by you.")+"  "
					+Lan.g(this,"Click the Trust button to add trust for this digital signature.");
			}
		}

		private void butTrust_Click(object sender,EventArgs e) {
			try {
				EmailMessages.TrustSignature(_x509Certificate2,EmailAttachNum);
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
				return;
			}
			MsgBox.Show(this,"Trust added for digital signature.");
			DialogResult=DialogResult.OK;
		}

	}
}