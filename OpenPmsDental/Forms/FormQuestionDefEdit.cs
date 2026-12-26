using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental{
	/// <summary></summary>
	public partial class FormQuestionDefEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary></summary>
		public bool IsNew;
		private QuestionDef _questionDef;
		private QuestionDef _questionDefOld;

		///<summary></summary>
		public FormQuestionDefEdit(QuestionDef questionDef)
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<QuestionDef>(textQuestion,nameof(QuestionDef.Description));
			Lan.F(this);
			_questionDef=questionDef;
			_questionDefOld=SetupListsL.Copy(questionDef);
		}

		private void FormQuestionDefEdit_Load(object sender, System.EventArgs e) {
			listType.Items.AddEnums<QuestionType>();
			listType.SetSelectedEnum(_questionDef.QuestType);
			textQuestion.Text=_questionDef.Description;
		}

		private void buttonDelete_Click(object sender,EventArgs e) {
			if(IsNew){
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!SetupListsL.TrySave(() => QuestionDefs.Delete(_questionDef))) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			_questionDef.QuestType=listType.GetSelected<QuestionType>();
			_questionDef.Description=textQuestion.Text;
			bool isSaved=SetupListsL.TrySave(() => {
				if(IsNew){
					QuestionDefs.Insert(_questionDef);
				}
				else{
					QuestionDefs.Update(_questionDef,_questionDefOld);
				}
			},_questionDef,_questionDefOld);
			if(!isSaved) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}