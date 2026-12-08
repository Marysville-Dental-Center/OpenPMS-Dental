// API-SET-2 (docs/specs/api-practice-settings.md, section 4.1): the "Conditional Logic" boxes of every eForm field editor, with the built-in
// condition "Patient is a minor". The editors keep Open Dental's boxes (the parent's label, the value(s), Pick); chosen from the picker, the condition
// shows as "Patient is a minor" with no value to pick, and is stored as ConditionalParent {PatientIsMinor} with an empty ConditionalValue. Any other
// parent works as in Open Dental. The rules are EFormMinorRules'.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using WpfControls.UI;

namespace WpfControls {
	///<summary>One editor's parent and value boxes. Make it in the editor's Load, after the field and its siblings are set.</summary>
	public sealed class EFormConditionBoxes {
		private readonly TextBox _textCondParent;
		private readonly TextBox _textCondValue;
		private readonly Button _butPickValue;
		private List<EFormField> _listEFormFields=new List<EFormField>();
		///<summary>True while the parent box shows the built-in condition as loaded or picked (so a field labelled "Patient is a minor" typed by hand
		///keeps Open Dental's meaning).</summary>
		private bool _isPatientIsMinorChosen;
		private bool _isSettingText;

		public EFormConditionBoxes(TextBox textCondParent,TextBox textCondValue,Button butPickValue) {
			_textCondParent=textCondParent;
			_textCondValue=textCondValue;
			_butPickValue=butPickValue;
			_textCondParent.TextChanged+=TextCondParent_TextChanged;
		}

		///<summary>Shows the field's stored condition: "Patient is a minor", or the parent's label and its value(s) as Open Dental shows them.</summary>
		public void Load(List<EFormField> listEFormFields,string conditionalParent,string conditionalValue) {
			_listEFormFields=listEFormFields;
			if(EFormMinorRules.IsPatientIsMinor(conditionalParent)) {
				SetPatientIsMinor();
				return;
			}
			SetParentText(conditionalParent??"");
			_textCondValue.Text=EFormL.ConvertCondDbToVis(listEFormFields,conditionalParent??"",conditionalValue??"");
			SetValueEnabled();
		}

		///<summary>The parent chosen in the field picker (FrmEFormFieldPicker.ParentSelected).</summary>
		public void SetPicked(string parentSelected) {
			if(EFormMinorRules.IsPatientIsMinor(parentSelected)) {
				SetPatientIsMinor();
				return;
			}
			SetParentText(parentSelected??"");
			SetValueEnabled();
		}

		///<summary>Pick for the value(s): Open Dental's choices for the parent; the built-in condition has none.</summary>
		public void PickValue() {
			if(IsPatientIsMinor()) {
				MsgBox.Show("\""+EFormMinorRules.PatientIsMinorText+"\" has no value to pick: the field shows only for a patient younger than the minor age.");
				return;
			}
			_textCondValue.Text=EFormL.PickCondValues(_listEFormFields,_textCondParent.Text,_textCondValue.Text);
		}

		///<summary>True when the boxes hold the built-in condition.</summary>
		public bool IsPatientIsMinor() {
			return EFormMinorRules.IsPatientIsMinor(GetConditionalParent());
		}

		///<summary>The ConditionalParent to store.</summary>
		public string GetConditionalParent() {
			return EFormMinorRules.FromParentText(_textCondParent.Text,_listEFormFields,_isPatientIsMinorChosen);
		}

		///<summary>The ConditionalValue to store: empty for the built-in condition, else Open Dental's conversion of the value box.</summary>
		public string GetConditionalValue() {
			if(IsPatientIsMinor()) {
				return "";
			}
			return EFormL.ConvertCondVisToDb(_listEFormFields,_textCondParent.Text,_textCondValue.Text);
		}

		///<summary>"" when the parent exists (none, the built-in condition, or a field of the form), else Open Dental's message.</summary>
		public string GetParentProblem() {
			if(EFormMinorRules.DoesParentExist(GetConditionalParent(),_listEFormFields)) {
				return "";
			}
			return "That parent field does not exist.";
		}

		private void SetPatientIsMinor() {
			_isPatientIsMinorChosen=true;
			SetParentText(EFormMinorRules.PatientIsMinorText);
			_textCondValue.Text="";
			SetValueEnabled();
		}

		private void SetParentText(string text) {
			_isSettingText=true;
			try {
				_textCondParent.Text=text;
			}
			finally {
				_isSettingText=false;
			}
		}

		///<summary>The value box and its Pick are unavailable for the built-in condition.</summary>
		private void SetValueEnabled() {
			bool isEnabled=!IsPatientIsMinor();
			_textCondValue.IsEnabled=isEnabled;
			_butPickValue.IsEnabled=isEnabled;
		}

		private void TextCondParent_TextChanged(object? sender,EventArgs e) {
			if(_isSettingText) {
				return;
			}
			if(_isPatientIsMinorChosen && _textCondParent.Text!=EFormMinorRules.PatientIsMinorText) {
				_isPatientIsMinorChosen=false;//typed over: an ordinary parent again
			}
			SetValueEnabled();
		}
	}
}
