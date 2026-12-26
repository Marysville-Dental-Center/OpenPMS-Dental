using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using System.Collections.Generic;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormPerioEdit : FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public PerioExam PerioExamCur;
		private List<Provider> _listProviders;

		///<summary></summary>
		public FormPerioEdit()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<PerioExam>(textBoxNotes,nameof(PerioExam.Note));
			Lan.F(this);
		}

		private void FormPerioEdit_Load(object sender, System.EventArgs e) {
			textDate.Text=PerioExamCur.ExamDate.ToShortDateString();
			textBoxNotes.Text=PerioExamCur.Note;
			listProv.Items.Clear();
			_listProviders=Providers.GetDeepCopy(true);
			if(!_listProviders.Exists(x => x.ProvNum==PerioExamCur.ProvNum)) {
				Provider provider=Providers.GetProv(PerioExamCur.ProvNum);
				if(provider!=null) {
					_listProviders.Add(provider);//a hidden provider stays the exam's
				}
			}
			for(int i=0;i<_listProviders.Count;i++) {
				listProv.Items.Add(_listProviders[i].Abbr+(_listProviders[i].IsHidden ? " "+Lan.g(this,"(hidden)") : ""));
				if(_listProviders[i].ProvNum==PerioExamCur.ProvNum){
					listProv.SelectedIndex=i;
				}
			}
			//An exam without a provider shows none, and Save keeps it so unless one is picked.
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(string.IsNullOrEmpty(textDate.Text) || !textDate.IsValid()){
				MessageBox.Show(Lan.g(this,"Please fix data entry errors first."));
				return;
			}
			PerioExam perioExamOld=PerioExamCur.Copy();
			PerioExamCur.ExamDate=PIn.Date(textDate.Text);
			PerioExamCur.Note=PIn.String(textBoxNotes.Text);
			if(listProv.SelectedIndex!=-1) {
				PerioExamCur.ProvNum=_listProviders[listProv.SelectedIndex].ProvNum;
			}
			if(!ClinicalL.TrySave(() => PerioExams.Update(PerioExamCur,perioExamOld),PerioExamCur,perioExamOld)) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}