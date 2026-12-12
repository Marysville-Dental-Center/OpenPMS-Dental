using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Email;

namespace OpenPmsDental {
	///<summary>The Certificate button of Edit Email Address (open point O-13 of the .NET 10 plan, owner answer of 2026-11-08: "Yes, load Direct
	///provider's certificate from a file"). Imports the certificate the office's Direct provider (HISP) issued for the address, from its .pfx or
	///.p12 file and password, and the provider's trust anchor. Open Dental registered the certificate with its own servers here, which are gone.
	///OS-EMAIL: imported once into the practice's key store at the OpenPMS API (importEmailAddressCertificate, importEmailTrustAnchor), which
	///checks them by DirectCertificateImport's rules (docs/port-notes/DIRECT-CERT.md); Check is the import's dry run. This window shows what the
	///API found and asks before it replaces or trusts anything.</summary>
	public partial class FormEmailCertRegister:FormODBase {
		///<summary>The address the certificate is for: the Edit Email Address window's user name, which Direct sends from.</summary>
		private string _emailAddress;
		///<summary>The saved address the certificate is kept for (Edit Email Address saves a new address before it opens this window).</summary>
		private long _emailAddressNum;

		public FormEmailCertRegister(string emailAddress,long emailAddressNum) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_emailAddress=EmailMessages.GetAddressSimple(emailAddress);
			_emailAddressNum=emailAddressNum;
			textEmailAddress.Text=_emailAddress;
			openFileDialogCert.Filter=Lan.g(this,"Certificate with private key")+" (*.pfx;*.p12)|*.pfx;*.p12";
			openFileDialogAnchor.Filter=Lan.g(this,"Trust anchor certificate")+" (*.cer;*.crt;*.der;*.pem)|*.cer;*.crt;*.der;*.pem";
		}

		private void FormEmailCertRegister_Load(object sender,EventArgs e) {
			FillInStore();
		}

		///<summary>OS-EMAIL: what the practice's key store at the OpenPMS API holds for the address now, and whether a trust anchor trusts it.
		///</summary>
		private void FillInStore() {
			Cursor=Cursors.WaitCursor;
			try {
				textInStore.Text=EmailCertificateWindow.GetInStoreText(ApiEmail.GetClient(),_emailAddressNum,_emailAddress);
			}
			catch(ApiException ex) {
				textInStore.Text=Lan.g(this,"The practice's certificates could not be read")+": "+ex.Message;
			}
			finally {
				Cursor=Cursors.Default;
			}
		}

		private void butBrowse_Click(object sender,EventArgs e) {
			if(openFileDialogCert.ShowDialog()==DialogResult.OK) {
				textCertFilePath.Text=openFileDialogCert.FileName;
			}
		}

		///<summary>A changed file or password needs a new check before Import.</summary>
		private void textCertFile_TextChanged(object sender,EventArgs e) {
			textDetails.Text="";
			butImport.Enabled=false;
		}

		///<summary>The import's dry run at the OpenPMS API (importEmailAddressCertificate, DryRun): what an import would keep and replace. Null, with
		///the reason shown, when the file or the API refused it.</summary>
		private EmailCertificateImport CheckFile() {
			EmailCertificateFile emailCertificateFile=EmailCertificateWindow.ReadFile(textCertFilePath.Text,EmailCertificateWindow.MaxBytesPkcs12);
			if(emailCertificateFile.Error!="") {
				MessageBox.Show(this,emailCertificateFile.Error,Text);
				return null;
			}
			Cursor=Cursors.WaitCursor;
			try {
				return ApiEmail.GetClient().ImportCertificate(_emailAddressNum,emailCertificateFile.Base64,textPassword.Text,isDryRun:true,null);
			}
			catch(ApiException ex) {
				MessageBox.Show(this,ex.Message,Text);
				return null;
			}
			finally {
				Cursor=Cursors.Default;
			}
		}

		private void butCheck_Click(object sender,EventArgs e) {
			EmailCertificateImport emailCertificateImport=CheckFile();
			if(emailCertificateImport==null) {
				textDetails.Text="";
				butImport.Enabled=false;
				return;
			}
			textDetails.Text=EmailCertificateWindow.DescribeImport(emailCertificateImport);
			butImport.Enabled=true;
		}

		private void butImport_Click(object sender,EventArgs e) {
			EmailCertificateImport emailCertificateImportCheck=CheckFile();
			if(emailCertificateImportCheck==null) {
				textDetails.Text="";
				butImport.Enabled=false;
				return;
			}
			textDetails.Text=EmailCertificateWindow.DescribeImport(emailCertificateImportCheck);
			List<string> listThumbprintsReplaceAllowed=new List<string>();
			if(emailCertificateImportCheck.Replaced.Count>0) {
				//Only after asking: No imports nothing.
				if(MessageBox.Show(this,EmailCertificateWindow.GetReplaceQuestion(emailCertificateImportCheck),Text,MessageBoxButtons.YesNo)!=DialogResult.Yes) {
					return;
				}
				listThumbprintsReplaceAllowed=EmailCertificateWindow.GetReplaceThumbprints(emailCertificateImportCheck);
			}
			EmailCertificateFile emailCertificateFile=EmailCertificateWindow.ReadFile(textCertFilePath.Text,EmailCertificateWindow.MaxBytesPkcs12);
			if(emailCertificateFile.Error!="") {
				MessageBox.Show(this,emailCertificateFile.Error,Text);
				return;
			}
			EmailCertificateImport emailCertificateImport;
			Cursor=Cursors.WaitCursor;
			try {
				//The API keeps the certificate with its private key in the practice's key store and writes the security log (no password or key).
				emailCertificateImport=ApiEmail.GetClient().ImportCertificate(_emailAddressNum,emailCertificateFile.Base64,textPassword.Text,isDryRun:false,
					listThumbprintsReplaceAllowed);
			}
			catch(ApiException ex) {
				MessageBox.Show(this,ex.Message,Text);
				return;
			}
			finally {
				Cursor=Cursors.Default;
			}
			textPassword.Text="";//Also clears the details and turns Import off (textCertFile_TextChanged).
			FillInStore();
			MessageBox.Show(this,Lan.g(this,"The certificate was imported into the practice's key store; every computer sends with it.")+"\r\n\r\n"
				+EmailCertificateWindow.DescribeImport(emailCertificateImport),Text);
		}

		private void butBrowseAnchor_Click(object sender,EventArgs e) {
			if(openFileDialogAnchor.ShowDialog()==DialogResult.OK) {
				textAnchorFilePath.Text=openFileDialogAnchor.FileName;
			}
		}

		private void butImportAnchor_Click(object sender,EventArgs e) {
			EmailCertificateFile emailCertificateFile=EmailCertificateWindow.ReadFile(textAnchorFilePath.Text,EmailCertificateWindow.MaxBytesAnchor);
			if(emailCertificateFile.Error!="") {
				MessageBox.Show(this,emailCertificateFile.Error,Text);
				return;
			}
			EmailCertificateImport emailCertificateImportCheck;
			try {
				emailCertificateImportCheck=ApiEmail.GetClient().ImportTrustAnchor(emailCertificateFile.Base64,isDryRun:true);
			}
			catch(ApiException ex) {
				MessageBox.Show(this,ex.Message,Text);
				return;
			}
			string question=Lan.g(this,"Add this certificate to the practice's Direct trust anchors? Direct messages from every address whose certificate it "
				+"issued are then trusted.")+"\r\n\r\n"+EmailCertificateWindow.DescribeImport(emailCertificateImportCheck);
			if(MessageBox.Show(this,question,Text,MessageBoxButtons.YesNo)!=DialogResult.Yes) {
				return;
			}
			try {
				ApiEmail.GetClient().ImportTrustAnchor(emailCertificateFile.Base64,isDryRun:false);
			}
			catch(ApiException ex) {
				MessageBox.Show(this,ex.Message,Text);
				return;
			}
			textAnchorFilePath.Text="";
			FillInStore();
			MsgBox.Show(this,"The trust anchor was imported.");
		}

		private void butClose_Click(object sender,EventArgs e) {
			DialogResult=DialogResult.Cancel;
		}

	}
}
