using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental{
	///<summary>Email autograph edit.</summary>
	public partial class FormEmailAutographEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		///<summary></summary>
		public EmailAutograph EmailAutographCur;
		///<summary>LOST-CHANGES: the autograph as it was read.</summary>
		private EmailAutograph _emailAutographOld;

		///<summary></summary>
		public FormEmailAutographEdit(EmailAutograph emailAutograph,bool isNew=false)
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<EmailAutograph>(textDescription,nameof(EmailAutograph.Description));
			_textLimits.Set<EmailAutograph>(textEmailAddress,nameof(EmailAutograph.EmailAddress));
			_textLimits.Set<EmailAutograph>(textAutographText,nameof(EmailAutograph.AutographText));
			Lan.F(this);
			EmailAutographCur=emailAutograph;
			IsNew=isNew;
		}

		private void FormEmailTemplateEdit_Load(object sender, System.EventArgs e) {
			_emailAutographOld=EmailAutographCur.Copy();
			textDescription.Text=EmailAutographCur.Description;
			textEmailAddress.Text=EmailAutographCur.EmailAddress;
			textAutographText.Text=EmailAutographCur.AutographText;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textAutographText.Text=="") {
				MsgBox.Show(this,"Autograph Text cannot be blank.");
				return;
			}
			if(textDescription.Text==""){
				MsgBox.Show(this,"Description cannot be blank.");
				return;
			}
			EmailAutographCur.Description=textDescription.Text;
			EmailAutographCur.EmailAddress=textEmailAddress.Text;
			EmailAutographCur.AutographText=textAutographText.Text;
			bool isSaved=SetupListsL.TrySave(() => {
				if(IsNew) {
					EmailAutographs.Insert(EmailAutographCur);
				}
				else {
					ChangedElsewhereL.Save(this,() => EmailAutographs.Update(EmailAutographCur,_emailAutographOld));
				}
			},EmailAutographCur,_emailAutographOld);//refused, the list behind has what is stored
			if(!isSaved) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}