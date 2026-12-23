// CH-PAYERS (docs/specs/clearinghouse-followups.md, section 5): Edit Payer, one clearinghouse payer's settings as the OpenPMS API keeps them, or a
// payer the practice adds (Add Payer). Opened from Clearinghouse Payers. The API's calls run in a progress window, off the UI thread; the logic is
// in OpenPmsApiPayers. Carrier Edit is checked before the window opens and again before Save. PAYERS-ONE (docs/specs/consistency-fixes.md,
// section 5): Medicaid payer, saved to the program's electid rows of the payer's IDs after the API saved the payer (OpenPmsApiPayerList).
// CH-PAYERCARRIER (section 2): a payer with carriers shows its claims address and tax ID read only, as its carriers have them, each with Edit
// Carrier... (the carrier it comes from; shown again when it closes); the lines under Carriers say that claims follow the electronic ID and which
// carriers' claims are printed in the office. Adding carriers to a payer with its own typed values asks first, then clears them. F2b
// (docs/port-notes/CH-PAYERCARRIER.md): the address and tax ID shown are the API's values in use (PayerInUse), read with the payer and again
// after Edit Carrier; carriers chosen and not saved yet show them after Save. Nothing is worked out here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDental {
	///<summary>Edit Payer (PayerNum set: read on Load) or Add Payer (PayerNum 0). DialogResult OK once the API saved it; PayerSaved is the payer
	///as saved.</summary>
	public partial class FormClearinghousePayerEdit:FormODBase {
		private ClearinghouseApiClient? _clearinghouseApiClient;
		///<summary>The payer as read (the changes are what differs from it); a new PayerEdit for Add.</summary>
		private PayerEdit _payerEditOriginal=OpenPmsApiPayers.MakeNew();
		private string _eTag="";
		private List<string>? _listOrderApi;
		///<summary>Add's key, made when the window opens, so Save pressed again after a dropped connection replays.</summary>
		private readonly string _keyCreate=OpenPmsApiPayers.MakeCreateKey();

		///<summary>A carrier's name, and the carriers of a list, from the practice database (the gallery, which has none, replaces them).</summary>
		private Func<long,string> _funcCarrierName=Carriers.GetName;
		private Func<List<long>,List<Carrier>> _funcCarriers=GetCarriersFromDb;
		///<summary>PAYERS-ONE: the electid rows from the program's cache (the gallery replaces them), and whether the payer was Medicaid when read.
		///</summary>
		private Func<List<ElectID>> _funcElectIds=() => ElectIDs.GetDeepCopy();
		private bool _isMedicaidOriginal;

		///<summary>The payer to edit; 0 to add one.</summary>
		public long PayerNum { get; set; }
		///<summary>The payer as the API saved it, after OK.</summary>
		public ClearinghousePayer? PayerSaved { get; private set; }
		///<summary>CH-PAYERCARRIER: opened from Edit Carrier's Payer...: Edit Carrier... is not offered (that carrier's window is open under this one).
		///</summary>
		public bool IsOpenedFromCarrier { get; set; }

		public FormClearinghousePayerEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private bool IsCreate() {
			return PayerNum==0;
		}

		private ClearinghouseApiClient GetClient() {
			_clearinghouseApiClient??=OpenPmsApiClaimsToSend.CreateClient();
			return _clearinghouseApiClient;
		}

		private void FormClearinghousePayerEdit_Load(object sender,EventArgs e) {
			if(IsCreate()) {
				Text=Lan.g(this,"Add Payer");
				FillFields(_payerEditOriginal);
				return;
			}
			if(!LoadPayer()) {
				DialogResult=DialogResult.Cancel;
				Close();
			}
		}

		///<summary>Reads the payer and its ETag and fills the fields; false when it could not be read (said).</summary>
		private bool LoadPayer() {
			ClearinghousePayer? clearinghousePayer=null;
			string eTag="";
			string message="";
			bool isLoaded=false;
			long payerNum=PayerNum;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Reading the payer from the OpenPMS API...");
			bool isInUseServed=false;
			progressWin.ActionMain=() => {
				isLoaded=OpenPmsApiPayers.Load(GetClient(),payerNum,out clearinghousePayer,out eTag,out message);
				isInUseServed=isLoaded && OpenPmsApiPayers.IsInUseServed(GetClient());
			};
			progressWin.ShowDialog();
			if(!isLoaded || clearinghousePayer==null) {
				if(message!="") {
					MessageBox.Show(this,Lan.g(this,message));
				}
				return false;
			}
			_isInUseNotServed=!isInUseServed;
			SetPayer(clearinghousePayer,eTag);
			return true;
		}

		///<summary>Shows a payer as read (the gallery passes its fictional payer here).</summary>
		private void SetPayer(ClearinghousePayer clearinghousePayer,string eTag) {
			_eTag=eTag;
			_listOrderApi=clearinghousePayer.ChannelOrder;
			_payerEditOriginal=OpenPmsApiPayers.FromPayer(clearinghousePayer);
			_payerInUse=OpenPmsApiPayers.GetInUse(clearinghousePayer,!_isInUseNotServed);
			FillFields(_payerEditOriginal);
			_isMedicaidOriginal=OpenPmsApiPayerList.IsMedicaid(_payerEditOriginal.ListPayerIds,_funcElectIds());
			checkMedicaid.Checked=_isMedicaidOriginal;
		}

		///<summary>The carriers of the list from the practice database (the cache, read again when one is missing).</summary>
		private static List<Carrier> GetCarriersFromDb(List<long> listCarrierNums) {
			return listCarrierNums.Distinct().Select(x => Carriers.GetCarrier(x)).Where(x => x!=null && x.CarrierNum!=0).ToList();
		}

		private void FillFields(PayerEdit payerEdit) {
			textName.Text=payerEdit.Name;
			textName.ReadOnly=!IsCreate();//the update has no name
			textPayerIds.Text=string.Join(", ",payerEdit.ListPayerIds);
			textPayerIds.ReadOnly=!payerEdit.IsPracticeAdded;//a payer the API made has the IDs of its carriers
			textFax.Text=FormatFax(payerEdit.FaxDigits);
			textAddress.Text=payerEdit.Address;
			textAddress2.Text=payerEdit.Address2;
			textCity.Text=payerEdit.City;
			textState.Text=payerEdit.State;
			textZip.Text=payerEdit.Zip;
			FillOrder(payerEdit.ListChannelOrder,0);
			textTaxId.ReadOnly=false;//FillCarriers sets it for a payer with carriers
			textTaxId.Text=payerEdit.TaxId;
			checkAutomatic.Checked=payerEdit.IsAutomatic;
			checkAutomatic.Enabled=!IsCreate();//the create has no ElectronicClaims: set by Edit once the payer exists
			textNotes.Text=payerEdit.Notes;
			textChannels.Text=payerEdit.ListChannelLines.Count==0 ? Lan.g(this,"None yet: a payer is reached by fax or mail once it has a number or address.")
				: string.Join(Environment.NewLine,payerEdit.ListChannelLines);
			FillCarriers(payerEdit.ListCarrierNums);
		}

		private static string FormatFax(string digits) {
			return digits.Length==10 ? digits.Substring(0,3)+"-"+digits.Substring(3,3)+"-"+digits.Substring(6) : digits;
		}

		private List<long> _listCarrierNums=new List<long>();
		///<summary>F2b: the payer's address and tax ID in use as the API gave them (Edit Carrier... opens the carrier each comes from); for the carriers
		///the API saved (Add Payer: none).</summary>
		private PayerInUse _payerInUse=new PayerInUse();
		///<summary>F2b: the API's capabilities do not list CarrierValuesInUse (read with the payer; the gallery sets it).</summary>
		private bool _isInUseNotServed;

		///<summary>The carriers, the lines under them, and the address and tax ID rows: read only, the API's values in use, for a payer with carriers
		///(empty, with a line, while the carriers chosen are not saved yet), typed for one with none.</summary>
		private void FillCarriers(List<long> listCarrierNums) {
			_listCarrierNums=new List<long>(listCarrierNums);
			textCarriers.Text=string.Join(", ",_listCarrierNums.Select(_funcCarrierName).Where(x => x!=""));
			List<Carrier> listCarriers=_funcCarriers(_listCarrierNums);
			PayerInUse? payerInUse=OpenPmsApiPayers.GetInUseShown(_payerInUse??new PayerInUse(),_listCarrierNums);//the gallery's window has no initializers
			List<string> listPayerIds=_payerEditOriginal.IsPracticeAdded && OpenPmsApiPayers.TryParsePayerIds(textPayerIds.Text,out List<string> listIdsTyped)
				? listIdsTyped : _payerEditOriginal.ListPayerIds;
			textCarrierNotes.Text=string.Join(Environment.NewLine,OpenPmsApiPayers.GetCarrierNotes(listCarriers,listPayerIds,x => Lan.g(this,x)));
			bool hasCarriers=_listCarrierNums.Count>0;
			labelAddressNote.Text=OpenPmsApiPayers.GetAddressNote(hasCarriers,x => Lan.g(this,x));
			labelAddressFrom.Text=OpenPmsApiPayers.GetAddressText(payerInUse,hasCarriers,_funcCarrierName,x => Lan.g(this,x));
			labelTaxIdFrom.Text=OpenPmsApiPayers.GetTaxIdText(payerInUse,hasCarriers,_funcCarrierName,x => Lan.g(this,x));
			//Not while the carriers chosen are not saved: the values in use are shown after Save.
			bool isEditCarrierShown=hasCarriers && !IsOpenedFromCarrier && payerInUse!=null;
			butEditCarrierAddress.Visible=isEditCarrierShown;
			butEditCarrierTaxId.Visible=isEditCarrierShown;
			//The first line takes the button's place when it is hidden (the no-carrier text is longer).
			int rightAddressLine=isEditCarrierShown ? butEditCarrierAddress.Left-(textCity.Left-labelCity.Right) : textAddress.Right;
			labelAddressNote.Width=rightAddressLine-labelAddressNote.Left;
			//As the tax ID: the boxes show the API's address in use read only (empty when there is none or it is shown after Save, as the line says);
			//a payer with no carrier types its own. The carriers' values shown before are cleared when the payer has none any more.
			bool wasCarriersShown=textTaxId.ReadOnly;
			TextBox[] arrayAddressBoxes=new[] { textAddress,textAddress2,textCity,textState,textZip };
			foreach(TextBox textBox in arrayAddressBoxes) {
				textBox.ReadOnly=hasCarriers;
			}
			textTaxId.ReadOnly=hasCarriers;
			if(hasCarriers) {
				ClearinghouseAddress? address=payerInUse?.Address;
				textAddress.Text=address?.Address??"";
				textAddress2.Text=address?.Address2??"";
				textCity.Text=address?.City??"";
				textState.Text=address?.State??"";
				textZip.Text=address?.Zip??"";
				textTaxId.Text=OpenPmsApiPayers.FormatTaxId(payerInUse?.TaxId??"");
			}
			else if(wasCarriersShown) {
				foreach(TextBox textBox in arrayAddressBoxes.Append(textTaxId)) {
					textBox.Text="";
				}
			}
		}

		///<summary>Clears the payer's own typed address and tax ID (carriers were added after the question).</summary>
		private void ClearTypedValues() {
			foreach(TextBox textBox in new[] { textAddress,textAddress2,textCity,textState,textZip,textTaxId }) {
				textBox.Text="";
			}
		}

		///<summary>The channels in the practice's order, the API's offered ones.</summary>
		private List<string> _listOrder=new List<string>();

		private void FillOrder(List<string> listChannels,int indexSelected) {
			_listOrder=new List<string>(listChannels);
			listOrder.Items.Clear();
			foreach(string channel in _listOrder) {
				listOrder.Items.Add(Lan.g(this,channel),channel);
			}
			if(indexSelected>=0 && indexSelected<_listOrder.Count) {
				listOrder.SelectedIndex=indexSelected;
			}
			//An order needs two channels: a new payer has none until the API offers its fax or mail (its order is set by Edit then).
			butUp.Enabled=_listOrder.Count>1;
			butDown.Enabled=_listOrder.Count>1;
		}

		private void butCarriers_Click(object sender,EventArgs e) {
			using FormCarriers formCarriers=new FormCarriers();
			formCarriers.IsMultiSelectMode=true;
			formCarriers.ListCarrierNumsSelected=new List<long>(_listCarrierNums);
			if(formCarriers.ShowDialog()!=DialogResult.OK) {
				return;
			}
			//CH-PAYERCARRIER: carriers added to a payer with its own address or tax ID typed: asked first, showing them; then they are cleared.
			PayerEdit payerEditBefore=GetEdited(out _);
			PayerEdit payerEditAfter=payerEditBefore.Copy();
			payerEditAfter.ListCarrierNums=new List<long>(formCarriers.ListCarrierNumsSelected);
			string question=OpenPmsApiPayers.GetCarriersAddedQuestion(payerEditBefore,payerEditAfter,x => Lan.g(this,x));
			if(question!="") {
				if(MessageBox.Show(this,question,Lan.g(this,"Edit Payer"),MessageBoxButtons.OKCancel)!=DialogResult.OK) {
					return;
				}
				ClearTypedValues();
			}
			FillCarriers(formCarriers.ListCarrierNumsSelected);
		}

		private void butEditCarrierAddress_Click(object? sender,EventArgs e) {
			EditCarrier(OpenPmsApiPayers.GetCarrierToEdit(_payerInUse.AddressCarrierNum,_listCarrierNums));
		}

		private void butEditCarrierTaxId_Click(object? sender,EventArgs e) {
			EditCarrier(OpenPmsApiPayers.GetCarrierToEdit(_payerInUse.TaxIdCarrierNum,_listCarrierNums));
		}

		///<summary>CH-PAYERCARRIER: Edit Carrier for the carrier a value comes from; F2b: after OK the API's values in use are read again.</summary>
		private void EditCarrier(long carrierNum) {
			if(carrierNum==0) {
				return;
			}
			Carrier carrier=Carriers.GetCarrier(carrierNum);
			if(carrier.CarrierNum==0) {
				return;
			}
			using FormCarrierEdit formCarrierEdit=new FormCarrierEdit();
			formCarrierEdit.CarrierCur=carrier.Copy();
			formCarrierEdit.IsOpenedFromPayer=true;
			formCarrierEdit.ShowDialog(this);
			if(formCarrierEdit.DialogResult==DialogResult.OK) {
				DataValid.SetInvalid(InvalidType.Carriers);
				ReadInUse();
			}
			FillCarriers(_listCarrierNums);
		}

		///<summary>F2b: reads the payer again for its values in use (the carrier changed), keeping what is typed. The new ETag is taken only when
		///nothing this window edits changed meanwhile; otherwise Save says someone changed the payer. A failed read is said; the values stay.</summary>
		private void ReadInUse() {
			if(IsCreate()) {
				return;
			}
			ClearinghousePayer? clearinghousePayer=null;
			string eTag="";
			string message="";
			bool isLoaded=false;
			long payerNum=PayerNum;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Reading the payer from the OpenPMS API...");
			progressWin.ActionMain=() => {
				isLoaded=OpenPmsApiPayers.Load(GetClient(),payerNum,out clearinghousePayer,out eTag,out message);
			};
			progressWin.ShowDialog();
			if(!isLoaded || clearinghousePayer==null) {
				if(message!="") {
					MessageBox.Show(this,Lan.g(this,message));
				}
				return;
			}
			_payerInUse=OpenPmsApiPayers.GetInUse(clearinghousePayer,!_isInUseNotServed);
			if(OpenPmsApiPayers.IsUnchanged(_payerEditOriginal,clearinghousePayer,_listOrderApi)) {
				_eTag=eTag;
				_listOrderApi=clearinghousePayer.ChannelOrder;
			}
		}

		private void butUp_Click(object sender,EventArgs e) {
			MoveOrder(-1);
		}

		private void butDown_Click(object sender,EventArgs e) {
			MoveOrder(1);
		}

		private void MoveOrder(int step) {
			int index=listOrder.SelectedIndex;
			if(index<0) {
				return;
			}
			OpenPmsApiPayers.MoveChannel(_listOrder,index,step);
			FillOrder(new List<string>(_listOrder),Math.Max(0,Math.Min(_listOrder.Count-1,index+step)));
		}

		///<summary>The payer as typed.</summary>
		private PayerEdit GetEdited(out bool isPayerIdsValid) {
			PayerEdit payerEdit=_payerEditOriginal.Copy();
			payerEdit.Name=textName.Text;
			isPayerIdsValid=true;
			if(payerEdit.IsPracticeAdded) {
				isPayerIdsValid=OpenPmsApiPayers.TryParsePayerIds(textPayerIds.Text,out List<string> listPayerIds);
				payerEdit.ListPayerIds=listPayerIds;
			}
			payerEdit.ListCarrierNums=new List<long>(_listCarrierNums);
			payerEdit.FaxDigits=textFax.Text;
			//CH-PAYERCARRIER: the address and tax ID are the payer's own only while it has no carrier (the rows then show the carriers').
			bool isTyped=_listCarrierNums.Count==0;
			payerEdit.Address=isTyped ? textAddress.Text : "";
			payerEdit.Address2=isTyped ? textAddress2.Text : "";
			payerEdit.City=isTyped ? textCity.Text : "";
			payerEdit.State=isTyped ? textState.Text : "";
			payerEdit.Zip=isTyped ? textZip.Text : "";
			payerEdit.ListChannelOrder=new List<string>(_listOrder);
			payerEdit.TaxId=isTyped ? textTaxId.Text : "";
			payerEdit.IsAutomatic=checkAutomatic.Checked;
			payerEdit.Notes=textNotes.Text;
			return payerEdit;
		}

		private void butSave_Click(object sender,EventArgs e) {
			PayerEdit payerEdit=GetEdited(out bool isPayerIdsValid);
			if(!isPayerIdsValid) {
				MsgBox.Show(this,OpenPmsApiPayers.MessagePayerIdsInvalid);
				return;
			}
			string error=OpenPmsApiPayers.Validate(payerEdit,IsCreate());
			if(error=="") {
				error=OpenPmsApiPayerList.ValidateMedicaid(payerEdit.ListPayerIds,checkMedicaid.Checked);
			}
			if(error!="") {
				MsgBox.Show(this,error);
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.CarrierEdit)) {
				return;
			}
			if(payerEdit.IsAutomatic && !_payerEditOriginal.IsAutomatic
				&& !MsgBox.Show(this,MsgBoxButtons.YesNo,OpenPmsApiClaimsToSend.MessageConfirmAutomatic))
			{
				return;
			}
			bool isSaved=false;
			bool isReloadNeeded=false;
			ClearinghousePayer? clearinghousePayer=null;
			string message="";
			PayerEdit payerEditOriginal=_payerEditOriginal;
			long payerNum=PayerNum;
			string eTag=_eTag;
			List<string>? listOrderApi=_listOrderApi;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Saving the payer in the OpenPMS API...");
			progressWin.ActionMain=() => {
				if(payerNum==0) {
					isSaved=OpenPmsApiPayers.Create(GetClient(),payerEdit,_keyCreate,out clearinghousePayer,out message);
				}
				else {
					isSaved=OpenPmsApiPayers.Save(GetClient(),payerNum,eTag,payerEditOriginal,payerEdit,listOrderApi,out clearinghousePayer,
						out isReloadNeeded,out message);
				}
			};
			progressWin.ShowDialog();
			if(!isSaved) {
				if(message!="") {
					MessageBox.Show(this,Lan.g(this,message));//409 and 422 in the API's words
				}
				if(isReloadNeeded) {
					LoadPayer();//412: the payer as it is now
				}
				return;
			}
			PayerSaved=clearinghousePayer;
			SaveMedicaid(payerEdit,clearinghousePayer);
			DialogResult=DialogResult.OK;
		}

		///<summary>PAYERS-ONE: after the API saved the payer, its Medicaid value to electid when the box changed or a Medicaid payer's IDs changed.
		///clearinghousePayer: the payer as saved (null when nothing of the API's changed).</summary>
		private void SaveMedicaid(PayerEdit payerEdit,ClearinghousePayer? clearinghousePayer) {
			List<string> listPayerIds=clearinghousePayer?.PayerIds??payerEdit.ListPayerIds;
			if(!OpenPmsApiPayerList.IsMedicaidSaveNeeded(_payerEditOriginal.ListPayerIds,_isMedicaidOriginal,listPayerIds,checkMedicaid.Checked)) {
				return;
			}
			//The payer is saved; a refusal here is shown, and the box is still to be set when the payer is opened again.
			InsuranceL.TrySave(() => OpenPmsApiPayerList.SaveMedicaid(clearinghousePayer?.PayerNum??PayerNum,listPayerIds,clearinghousePayer?.Name??payerEdit.Name,checkMedicaid.Checked));
		}
	}
}
