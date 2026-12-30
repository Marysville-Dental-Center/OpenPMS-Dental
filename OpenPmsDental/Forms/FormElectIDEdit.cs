using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDental.UI;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental {
	public partial class FormElectIDEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS

		///<summary>Must be set before calling Show() or ShowDialog().</summary>
		public ElectID ElectIDCur;

		public FormElectIDEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<ElectID>(textPayerID,nameof(ElectID.PayorID));
			_textLimits.Set<ElectID>(textCarrierName,nameof(ElectID.CarrierName));
			_textLimits.Set<ElectID>(textComments,nameof(ElectID.Comments));
			Lan.F(this);
		}

		private bool _isCommBridgeKnown;

		private void FormElectIDEdit_Load(object sender,EventArgs e) {
			textPayerID.Text=ElectIDCur.PayorID;
			textCarrierName.Text=ElectIDCur.CarrierName;
			textComments.Text=ElectIDCur.Comments;
			checkIsMedicaid.Checked=ElectIDCur.IsMedicaid;
			//FALLBACK until listElectIDs.CommBridge: whether a clearinghouse's list brought this payer is not told, so the box and the attributes are empty, and both names can be changed.
			_isCommBridgeKnown=!OpenPmsDentalBusiness.Api.Rows.ApiLeftOut.IsNotKnown(ElectIDCur,nameof(ElectID.CommBridge));
			if(_isCommBridgeKnown) {
				textPayerService.Text=ElectIDCur.CommBridge.ToString();
				if(ElectIDCur.CommBridge!=EclaimsCommBridge.None) {
					textPayerID.ReadOnly=true;
					textCarrierName.ReadOnly=true;
				}
			}
			gridAttributes.BeginUpdate();
			gridAttributes.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableApptProcs","Attribute"),190);
			gridAttributes.Columns.Add(col);
			col=new GridColumn(Lan.g("TableApptProcs","Value"),40,HorizontalAlignment.Center);
			gridAttributes.Columns.Add(col);
			FillAttributes();
			gridAttributes.EndUpdate();
		}

		private void FillAttributes() {
			if(!_isCommBridgeKnown) {
				return;
			}
			GridRow row;
			EclaimsCommBridge eclaimsCommBridge=ElectIDCur.CommBridge;
			List<long> listAttributes=new List<long>();
			if(ElectIDCur.Attributes!=null) {
				listAttributes=ElectIDCur.Attributes.Split(",",StringSplitOptions.RemoveEmptyEntries).Select(x=>PIn.Long(x,hasExceptions:false)).ToList();
			}
			switch(eclaimsCommBridge) {
				case EclaimsCommBridge.ClaimConnect:
					for(int i=0;i<Enum.GetValues(typeof(EnumClaimConnectPayerAttributes)).Length;i++) {
						row=new GridRow();
						row.Cells.Add(((EnumClaimConnectPayerAttributes)i).ToString());
						row.Cells.Add(listAttributes.Contains(i)?"X":"");
						gridAttributes.ListGridRows.Add(row);
					}
					break;
				case EclaimsCommBridge.EDS:
					for(int i=0;i<Enum.GetValues(typeof(EnumEDSPayerAttributes)).Length;i++) {
						row=new GridRow();
						row.Cells.Add(((EnumEDSPayerAttributes)i).ToString());
						string value=listAttributes.Contains(i)?"X":"";
						if((EnumEDSPayerAttributes)i==EnumEDSPayerAttributes.DefaultClaimTP) {
							value=listAttributes.Contains(i)?"ELEC":"PAPER";
						}
						if((EnumEDSPayerAttributes)i==EnumEDSPayerAttributes.PayerType) {
							value=listAttributes.Contains(i)?"D":"M";
						}
						row.Cells.Add(value);
						gridAttributes.ListGridRows.Add(row);
					}
					break;
				default:
					break;
			}
			return;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textPayerID.Text=="") {
				MsgBox.Show(this,"Payer ID cannot be blank.");
				return;
			}
			if(textCarrierName.Text=="") {
				MsgBox.Show(this,"Carrier name cannot be blank.");
				return;
			}
			ElectID electIDOld=ElectIDCur.Copy();
			ElectIDCur.PayorID=textPayerID.Text;
			ElectIDCur.CarrierName=textCarrierName.Text;
			ElectIDCur.Comments=textComments.Text;
			ElectIDCur.IsMedicaid=checkIsMedicaid.Checked;
			if(InsuranceCalls.IsOn()) {//MA-ROUTE-INS
				if(InsuranceL.TrySave(() => {
						if(ElectIDCur.ElectIDNum==0) {
							ElectIDs.Insert(ElectIDCur);
							return;
						}
						ElectIDs.Update(ElectIDCur,electIDOld);
					},ElectIDCur,electIDOld))
				{
					DialogResult=DialogResult.OK;
				}
				return;
			}
			if(ElectIDCur.ElectIDNum==0) {
				ElectIDs.Insert(ElectIDCur);
			}
			else {
				ElectIDs.Update(ElectIDCur);
			}
			DialogResult=DialogResult.OK;
		}

	}
}