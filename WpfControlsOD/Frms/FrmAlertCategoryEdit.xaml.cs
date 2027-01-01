using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.TasksArea;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmAlertCategoryEdit:FrmODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		private List<AlertType> _listAlertTypesShown;
		private List<AlertCategoryLink> _listAlertCategoryLinksOld;//New list generated on OK click.
		private AlertCategory _alertCategory;

		public FrmAlertCategoryEdit(AlertCategory alertCategory) {
			InitializeComponent();
			_textLimits.Set<AlertCategory>(textDesc,nameof(AlertCategory.Description));
			_alertCategory=alertCategory;
			Load+=FrmAlertCategoryEdit_Load;
			listBoxAlertTypes.MouseDown+=listBoxAlertTypes_MouseDown;
			PreviewKeyDown+=FrmAlertCategoryEdit_PreviewKeyDown;
		}
		
		private void FrmAlertCategoryEdit_Load(object sender,EventArgs e) {
			Lang.F(this);
			textDesc.Text=AlertCategories.GetDescriptionShown(_alertCategory);
			_listAlertTypesShown=Enum.GetValues(typeof(AlertType)).OfType<AlertType>().ToList();
			_listAlertTypesShown.RemoveAll(x => GenericTools.IsODHQ(x));
			if(_alertCategory.IsHQCategory) {
				textDesc.IsEnabled=false;
				butDelete.IsEnabled=false;
				butSave.IsEnabled=false;
			}
			_listAlertCategoryLinksOld=AlertCategoryLinks.GetForCategory(_alertCategory.AlertCategoryNum);
			InitAlertTypeSelections();
		}

		private void InitAlertTypeSelections() {
			listBoxAlertTypes.Items.Clear();
			List<AlertType> listAlertTypes=_listAlertCategoryLinksOld.Select(x => x.AlertType).ToList();
			for(int i=0;i<_listAlertTypesShown.Count;i++) {
				listBoxAlertTypes.Items.Add(Lans.g(this,_listAlertTypesShown[i].GetDescription()));
				int index=listBoxAlertTypes.Items.Count-1;
				listBoxAlertTypes.SetSelected(index,listAlertTypes.Contains(_listAlertTypesShown[i]));
			}
		}

		private void listBoxAlertTypes_MouseDown(object sender,MouseButtonEventArgs e) {
			if(_alertCategory.IsHQCategory) {
				InitAlertTypeSelections();
				MsgBox.Show(this,"You can only edit custom alert categories.");
			}
		}

		private void FrmAlertCategoryEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			string descriptionOld=_alertCategory.Description;
			_alertCategory.Description=textDesc.Text;
			List<AlertType> listAlertTypesSelected=listBoxAlertTypes.SelectedIndices
				.OfType<int>()
				.Select(x => (AlertType)_listAlertTypesShown[x])
				.ToList();
			if(TaskCalls.IsOn()) {//MA-ROUTE-TASKS: a type the window does not show stays
				List<AlertType> listAlertTypesOld=_listAlertCategoryLinksOld.Select(x => x.AlertType).Distinct().ToList();
				List<AlertType> listAlertTypes=listAlertTypesSelected.Union(listAlertTypesOld.Where(x => !_listAlertTypesShown.Contains(x))).ToList();
				if(!SetupListsL.TrySave(() => AlertSaves.SaveCategory(_alertCategory,descriptionOld,listAlertTypes,listAlertTypesOld))) {
					_alertCategory.Description=descriptionOld;
					return;
				}
				DataValid.SetInvalidNoSignal(InvalidType.AlertCategoryLinks,InvalidType.AlertCategories);
				IsDialogOK=true;
				return;
			}
			List<AlertCategoryLink> listAlertCategoryLinksNew=_listAlertCategoryLinksOld.Select(x => x.Copy()).ToList();
			listAlertCategoryLinksNew.RemoveAll(x => _listAlertTypesShown.Contains(x.AlertType) && !listAlertTypesSelected.Contains(x.AlertType));//Remove unselected AlertTypes; one the window does not show stays
			for(int i=0;i<listAlertTypesSelected.Count;i++) {
				if(!_listAlertCategoryLinksOld.Exists(x => x.AlertType==listAlertTypesSelected[i])) {//Add newly selected AlertTypes.
					listAlertCategoryLinksNew.Add(new AlertCategoryLink(_alertCategory.AlertCategoryNum,listAlertTypesSelected[i]));
				}
			}
			AlertCategoryLinks.Sync(listAlertCategoryLinksNew,_listAlertCategoryLinksOld);
			AlertCategories.Update(_alertCategory);
			DataValid.SetInvalid(InvalidType.AlertCategoryLinks,InvalidType.AlertCategories);
			IsDialogOK=true;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Are you sure you would like to delete this?")) {
				return;
			}
			if(TaskCalls.IsOn()) {//MA-ROUTE-TASKS
				if(!SetupListsL.TrySave(() => AlertSaves.DeleteCategory(_alertCategory.AlertCategoryNum))) {
					return;
				}
				DataValid.SetInvalidNoSignal(InvalidType.AlertCategories,InvalidType.AlertCategoryLinks);
				IsDialogOK=true;
				return;
			}
			AlertCategoryLinks.DeleteForCategory(_alertCategory.AlertCategoryNum);
			AlertCategories.Delete(_alertCategory.AlertCategoryNum);
			DataValid.SetInvalid(InvalidType.AlertCategories,InvalidType.AlertCategories);
			IsDialogOK=true;
		}

	}
}