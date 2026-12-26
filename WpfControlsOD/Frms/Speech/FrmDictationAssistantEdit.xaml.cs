// SCRIBE-1d (docs/specs/scribe-1-dictation.md, section 8): the providers whose dictations one user may review (the OpenPMS API's review assistants).
// Save sends the whole list (Setup > Chart > Dictation does it); a refusal keeps the window open.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmDictationAssistantEdit:FrmODBase {
		private readonly SpeechReviewAssistant? _speechReviewAssistant;
		private readonly List<ApiSettingChoice> _listUsersOffered;
		private readonly IReadOnlyList<ApiSettingChoice> _listUsers;
		private readonly IReadOnlyList<ApiSettingChoice> _listProviders;
		private readonly Func<SpeechReviewAssistant,System.Threading.Tasks.Task<DictationSaveAnswer>> _funcSave;
		private bool _isBusy;

		///<summary>speechReviewAssistant: the one to edit, null for a new one; listUsersHad: the users in the list already, who are not offered.</summary>
		public FrmDictationAssistantEdit(SpeechReviewAssistant? speechReviewAssistant,IReadOnlyCollection<long> listUsersHad,
			IReadOnlyList<ApiSettingChoice> listUsers,IReadOnlyList<ApiSettingChoice> listProviders,
			Func<SpeechReviewAssistant,System.Threading.Tasks.Task<DictationSaveAnswer>> funcSave)
		{
			_speechReviewAssistant=speechReviewAssistant;
			_listUsers=listUsers;
			_listProviders=listProviders;
			_funcSave=funcSave;
			_listUsersOffered=listUsers.Where(x => !x.IsHidden && !listUsersHad.Contains(x.Num)).ToList();
			InitializeComponent();
			Load+=FrmDictationAssistantEdit_Load;
			PreviewKeyDown+=FrmDictationAssistantEdit_PreviewKeyDown;
			FormClosing+=(sender,e) => e.Cancel=_isBusy;
		}

		private void FrmDictationAssistantEdit_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelNote.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			if(_speechReviewAssistant==null) {
				comboUser.Items.AddList(_listUsersOffered,x => x.ToString());
			}
			else {
				comboUser.Items.Add(DictationSetupTexts.GetUserText(_listUsers,_speechReviewAssistant.UserNum));
				comboUser.SelectedIndex=0;
				comboUser.IsEnabled=false;
			}
			List<long> listProvNums=_speechReviewAssistant==null ? new List<long>() : _speechReviewAssistant.ProvNums;
			List<ApiSettingChoice> listOffered=DictationSetupTexts.GetOffered(_listProviders,listProvNums);
			//One this computer does not know stays in the list until staff uncheck it.
			listOffered.AddRange(listProvNums.Where(x => !_listProviders.Any(y => y.Num==x)).Distinct()
				.Select(x => new ApiSettingChoice(x,DictationSetupTexts.GetProviderText(_listProviders,x))));
			for(int i=0;i<listOffered.Count;i++) {
				listProviders.Items.Add(listOffered[i].ToString(),listOffered[i]);
				listProviders.SetSelected(i,listProvNums.Contains(listOffered[i].Num));
			}
		}

		private async void butSave_Click(object? sender,EventArgs e) {
			try {
				if(_isBusy) {
					return;
				}
				long userNum=_speechReviewAssistant!=null ? _speechReviewAssistant.UserNum : comboUser.SelectedItem is ApiSettingChoice apiSettingChoice
					? apiSettingChoice.Num : 0;
				List<long> listProvNums=listProviders.GetListSelected<ApiSettingChoice>().Select(x => x.Num).ToList();
				if(userNum==0) {
					MsgBox.Show(this,"Choose the user.");
					return;
				}
				if(listProvNums.Count==0) {
					MsgBox.Show(this,"Check at least one provider. To take the user out of the list, use Remove User.");
					return;
				}
				DictationSaveAnswer dictationSaveAnswer;
				_isBusy=true;
				butSave.IsEnabled=false;
				butCancel.IsEnabled=false;
				try {
					dictationSaveAnswer=await _funcSave(new SpeechReviewAssistant { UserNum=userNum,ProvNums=listProvNums });
				}
				finally {
					_isBusy=false;
					butSave.IsEnabled=true;
					butCancel.IsEnabled=true;
				}
				if(dictationSaveAnswer.Problem=="") {
					IsDialogOK=true;
					return;
				}
				MsgBox.Show(this,dictationSaveAnswer.Problem);
				if(dictationSaveAnswer.IsStale) {
					IsDialogOK=false;
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("Dictation Setup: who may review could not be saved: "+ex.GetType().Name);
				MsgBox.Show(this,"It could not be saved: "+ex.Message);
			}
		}

		private void FrmDictationAssistantEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,EventArgs.Empty);
			}
			else if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,EventArgs.Empty);
			}
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			IsDialogOK=false;
		}
	}
}
