using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDental{
	/// <summary></summary>
	public partial class FormLetterEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		public Letter LetterCur;
		///<summary>As loaded.</summary>
		private Letter _letterOld;

		///<summary></summary>
		public FormLetterEdit()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Letter>(textDescription,nameof(Letter.Description));
			_textLimits.Set<Letter>(textBody,nameof(Letter.BodyText));
			Lan.F(this);
		}

		private void FormLetterEdit_Load(object sender, System.EventArgs e) {
			_letterOld=SetupListRefusal.CopyOf(LetterCur);
			textDescription.Text=LetterCur.Description;
			textBody.Text=LetterCur.BodyText;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			LetterCur.Description=textDescription.Text;
			LetterCur.BodyText=textBody.Text;
			bool isSaved=SetupSaveL.TrySave(() => {
				if(IsNew){
					Letters.Insert(LetterCur);
					return;
				}
				Letters.Update(LetterCur,_letterOld);
			},LetterCur,_letterOld);
			if(!isSaved) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}