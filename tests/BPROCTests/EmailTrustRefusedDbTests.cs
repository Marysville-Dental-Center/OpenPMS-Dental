// E-mail trust for Direct when the OpenPMS API refuses it. Edit Referral says in its own words that no certificate was found, saves nothing, keeps what was typed and gives the cursor back; the signature's window
// opens although the trust can't be read; and a template or an autograph whose deletion is refused stays, with the reason told. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Email;
using EmailAddress=OpenPmsDentalBusiness.EmailAddress;
using EmailAutograph=OpenPmsDentalBusiness.EmailAutograph;
using EmailMessage=OpenPmsDentalBusiness.EmailMessage;
using EmailTemplate=OpenPmsDentalBusiness.EmailTemplate;

namespace BPROCTests {
	[TestClass]
	public class EmailTrustRefusedDbTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const string REFUSAL="Synthetic refusal";
		private const string NO_CERTIFICATE="no_certificate_found";
		private readonly List<string> _listTold=new List<string>();
		private Referral? _referral;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			SetupListsL.ActionShowOverride=_listTold.Add;
			EmailSaveL.ActionShowOverride=_listTold.Add;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiEmail.FuncGetSessionOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			SetupListsL.ActionShowOverride=null;
			EmailSaveL.ActionShowOverride=null;
			if(_referral!=null) {
				DataCore.NonQ("DELETE FROM referral WHERE ReferralNum="+POut.Long(_referral.ReferralNum));
				Referrals.RefreshCache();
			}
		}

		private static IEnumerable<Control> GetControls(Control control) => control.Controls.Cast<Control>().SelectMany(x => GetControls(x).Prepend(x));

		private static void Refuse(int status,string code) {
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Email;
			ApiEmail.FuncGetSessionOverride=() => throw new ApiException("trustEmailCorrespondent",status,code,"r1",REFUSAL);
		}

		[TestMethod]
		public void AnAddressWithoutACertificate_IsNotTrusted_AndAnotherRefusalIsThrown() {
			Refuse(422,NO_CERTIFICATE);
			Assert.IsFalse(EmailMessages.TryAddTrustDirect("sample@example.com"));
			Refuse(422,"invalid_value");
			Assert.ThrowsExactly<ApiException>(() => EmailMessages.TryAddTrustDirect("sample@example.com"));
			Refuse(403,NO_CERTIFICATE);
			Assert.ThrowsExactly<ApiException>(() => EmailMessages.TryAddTrustDirect("sample@example.com"));
		}

		[TestMethod]
		[Timeout(180000)]
		[DataRow(422,NO_CERTIFICATE)]
		[DataRow(403,"permission_denied")]
		[DataRow(0,"no_answer")]
		public void EditReferral_WhoseTrustIsRefused_SavesNothing_AndKeepsWhatWasTyped(int status,string code) {
			_referral=new Referral { LName="Sample",FName="Robin",EMail="sample@example.com",Note="As before",IsDoctor=true };
			_referral.ReferralNum=OpenPmsDentalBusiness.Crud.ReferralCrud.Insert(_referral);
			Referrals.RefreshCache();
			List<string> listMessages=WindowRig.Run(() => {
				FrmReferralEdit frmReferralEdit=new FrmReferralEdit(_referral.Copy());
				frmReferralEdit.Show();
				using Form form=(Form)typeof(FrmODBase).GetField("_formFrame",FLAGS)!.GetValue(frmReferralEdit)!;//gone at the end: a refused save leaves the window open
				form.Location=new System.Drawing.Point(-10000,-10000);
				Application.DoEvents();
				object get(string name) => typeof(FrmReferralEdit).GetField(name,FLAGS)!.GetValue(frmReferralEdit)!;
				PropertyInfo property(string name,string propertyName) => get(name).GetType().GetProperty(propertyName)!;
				property("textNotes","Text").SetValue(get("textNotes"),"Typed now");
				property("checkEmailTrustDirect","Checked").SetValue(get("checkEmailTrustDirect"),true);
				Refuse(status,code);
				typeof(FrmReferralEdit).GetMethod("butSave_Click",FLAGS)!.Invoke(frmReferralEdit,new object?[] { null,EventArgs.Empty });
				Assert.IsFalse(frmReferralEdit.IsDialogOK);
				Assert.AreEqual("Typed now",property("textNotes","Text").GetValue(get("textNotes")));
				Assert.AreNotEqual(System.Windows.Input.Cursors.Wait,frmReferralEdit.Cursor,"The cursor is back.");
			});
			if(code==NO_CERTIFICATE) {
				Assert.AreEqual("",string.Join("|",_listTold));
				Assert.HasCount(1,listMessages,string.Join("|",listMessages));
				StringAssert.Contains(listMessages[0],"we were unable to locate the public certificate for the address");
			}
			else {
				Assert.AreEqual(REFUSAL,string.Join("|",_listTold));
				Assert.AreEqual("",string.Join("|",listMessages));
			}
			Referral referral=OpenPmsDentalBusiness.Crud.ReferralCrud.SelectOne(_referral.ReferralNum);
			Assert.AreEqual(("As before",false),(referral.Note,referral.IsTrustedDirect));
		}

		///<summary>The trust needs the right to send e-mail. Somebody without it could not save anything of a referral that was trusted already.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(false)]
		[DataRow(true)]
		public void EditReferral_ThatIsTrustedAlready_AsksOnlyForAnotherAddress(bool isAddressChanged) {
			_referral=new Referral { LName="Sample",FName="Robin",EMail="sample@example.com",Note="As before",IsDoctor=true,IsTrustedDirect=true };
			_referral.ReferralNum=OpenPmsDentalBusiness.Crud.ReferralCrud.Insert(_referral);
			Referrals.RefreshCache();
			WindowRig.Run(() => {
				FrmReferralEdit frmReferralEdit=new FrmReferralEdit(_referral.Copy());
				frmReferralEdit.Show();
				using Form form=(Form)typeof(FrmODBase).GetField("_formFrame",FLAGS)!.GetValue(frmReferralEdit)!;//gone at the end: a refused save leaves the window open
				form.Location=new System.Drawing.Point(-10000,-10000);
				Application.DoEvents();
				void type(string name,string text) {
					object control=typeof(FrmReferralEdit).GetField(name,FLAGS)!.GetValue(frmReferralEdit)!;
					control.GetType().GetProperty("Text")!.SetValue(control,text);
				}
				type("textNotes","Typed now");
				if(isAddressChanged) {
					type("textEmail","other@example.com");
				}
				Refuse(403,"permission_denied");
				typeof(FrmReferralEdit).GetMethod("butSave_Click",FLAGS)!.Invoke(frmReferralEdit,new object?[] { null,EventArgs.Empty });
				Application.DoEvents();
			});
			Assert.AreEqual(isAddressChanged ? REFUSAL : "",string.Join("|",_listTold));
			Referral referral=OpenPmsDentalBusiness.Crud.ReferralCrud.SelectOne(_referral.ReferralNum);
			Assert.AreEqual((isAddressChanged ? "As before" : "Typed now","sample@example.com",true),(referral.Note,referral.EMail,referral.IsTrustedDirect));
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheSignaturesWindow_OpensWhenTheTrustCannotBeRead() {
			using RSA rsa=RSA.Create(2048);
			using X509Certificate2 x509Certificate2=new CertificateRequest("E=sample@example.com",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1)
				.CreateSelfSigned(new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero),new DateTimeOffset(2027,1,1,0,0,0,TimeSpan.Zero));
			Refuse(503,"unavailable");
			WindowRig.Run(() => {
				using FormEmailDigitalSignature formEmailDigitalSignature=new FormEmailDigitalSignature(x509Certificate2);
				WindowRig.Call(formEmailDigitalSignature,"FormEmailDigitalSignature_Load");
				string getText(string name) => ((Control)typeof(FormEmailDigitalSignature).GetField(name,FLAGS)!.GetValue(formEmailDigitalSignature)!).Text;
				Assert.AreEqual("sample@example.com",getText("textSignedBy"));
				Assert.AreEqual("Not known",getText("textTrustStatus"));
				StringAssert.Contains(getText("textTrustExplanation"),REFUSAL);
			});
		}

		[TestMethod]
		[Timeout(180000)]
		[DataRow("butDeleteTemplate_Click","listTemplates")]
		[DataRow("butDeleteAutograph_Click","listAutographs")]
		public void ATemplateOrAutograph_WhoseDeletionIsRefused_Stays(string method,string nameList) {
			Refuse(409,"in_use");
			WindowRig.Run(() => {
				using FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(new EmailMessage { FromAddress="sample@example.com",ToAddress="ann@example.com",Subject="Sample",BodyText="Sample text" },
					new EmailAddress());
				object listBox=typeof(FormEmailMessageEdit).GetField(nameList,FLAGS)!.GetValue(formEmailMessageEdit)!;
				if(listBox is System.Windows.Forms.ListBox listBoxTemplates) {
					WindowRig.Set(formEmailMessageEdit,"_listEmailTemplates",new List<EmailTemplate> { new EmailTemplate { EmailTemplateNum=7,Description="Sample" } });
					listBoxTemplates.Items.Add("Sample");
					listBoxTemplates.SelectedIndex=0;
				}
				else {
					((OpenPmsDental.UI.ListBox)listBox).Items.AddList(new List<EmailAutograph> { new EmailAutograph { EmailAutographNum=7,Description="Sample" } },x => x.Description);
					((OpenPmsDental.UI.ListBox)listBox).SelectedIndex=0;
				}
				WindowRig.Call(formEmailMessageEdit,method);
				Assert.AreEqual(1,(listBox as System.Windows.Forms.ListBox)?.Items.Count??((OpenPmsDental.UI.ListBox)listBox).Items.Count);
			},form => {
				Button? button=GetControls(form).OfType<Button>().FirstOrDefault(x => x.Text.Replace("&","")=="OK");
				if(button!=null) {
					form.BeginInvoke(new Action(button.PerformClick));
				}
				return button!=null;
			});
			Assert.AreEqual(REFUSAL,string.Join("|",_listTold));
		}
	}
}
