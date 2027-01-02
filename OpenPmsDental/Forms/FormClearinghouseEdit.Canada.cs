// LEGACY-SEND, slice LS-7 (docs/specs/canada-claims-program.md): the folder of a connection to Canada's claim networks. Every message goes into it as a file, and its answer is awaited there
// (Canadian.GetServiceFolder), whatever "Use Claim Export Path" says, so that box is not shown for them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDental {
	public partial class FormClearinghouseEdit {
		private UI.Button? _butBrowseExportPath;
		private Label? _labelExportPathCanada;
		private Label? _labelNotCertified;
		private Label? _labelSoftwareNumber;
		private TextBox? _textSoftwareNumber;

		private bool IsCanadianConnection() {
			return Canadian.IsConnection(comboCommBridge.GetSelected<EclaimsCommBridge>());
		}

		///<summary>In the place of Use Claim Export Path, beside the folder's box. Shown for Canada's connections alone.</summary>
		private void MakeCanadaControls() {
			_butBrowseExportPath=new UI.Button { Name="butBrowseExportPath",Text=Lan.g(this,"Browse"),Visible=false,TabIndex=textExportPath.TabIndex,
				Bounds=new Rectangle(checkIsClaimExportAllowed.Left,textExportPath.Top,LayoutManager.Scale(75),textExportPath.Height) };
			_butBrowseExportPath.Click+=butBrowseExportPath_Click;
			LayoutManager.Add(_butBrowseExportPath,this);
			int left=_butBrowseExportPath.Right+LayoutManager.Scale(8);
			int top=textLocationID.Bottom;//two lines, exactly between the row above and the list below
			_labelExportPathCanada=new Label { Name="labelExportPathCanada",Text=Lan.g("Canadian",Canadian.TextServiceFolder),TextAlign=ContentAlignment.MiddleLeft,Visible=false,
				Bounds=new Rectangle(left,top,ClientSize.Width-LayoutManager.Scale(8)-left,listBoxEraBehavior.Top-top) };
			LayoutManager.Add(_labelExportPathCanada,this);
			left=listBoxEraBehavior.Left;
			top=listBoxEraBehavior.Bottom+LayoutManager.Scale(4);//two lines, in the empty place under the list
			_labelNotCertified=new Label { Name="labelNotCertified",Text=Lan.g("Canadian",CdaCertification.TextNotCertified),TextAlign=ContentAlignment.TopLeft,Visible=false,
				Bounds=new Rectangle(left,top,ClientSize.Width-LayoutManager.Scale(8)-left,LayoutManager.Scale(34)) };
			LayoutManager.Add(_labelNotCertified,this);
			//In the row of Location ID, which Canada has no use for, over the words on the folder. The box is ISA08's, whose own among the X12 fields is not shown then.
			_labelSoftwareNumber=new Label { Name="labelSoftwareNumber",Text=Lan.g("Canadian",CdaCertification.TextSoftwareNumberLabel),TextAlign=ContentAlignment.MiddleRight,Visible=false,
				Bounds=new Rectangle(left,textLocationID.Top,LayoutManager.Scale(230),textLocationID.Height) };
			LayoutManager.Add(_labelSoftwareNumber,this);
			_textSoftwareNumber=new TextBox { Name="textSoftwareNumber",Text=textISA08.Text,MaxLength=textISA08.MaxLength,Font=textLocationID.Font,AutoSize=false,Visible=false,TabIndex=textLocationID.TabIndex,
				Bounds=new Rectangle(_labelSoftwareNumber.Right+LayoutManager.Scale(6),textLocationID.Top,LayoutManager.Scale(60),textLocationID.Height) };
			_textSoftwareNumber.TextChanged+=(sender,e) => textISA08.Text=_textSoftwareNumber.Text;
			textISA08.TextChanged+=(sender,e) => _textSoftwareNumber.Text=textISA08.Text;
			LayoutManager.Add(_textSoftwareNumber,this);
		}

		private void ShowCanada(bool isCanadian) {
			if(isCanadian) {
				checkIsClaimExportAllowed.Visible=false;
			}
			if(_butBrowseExportPath!=null) {
				_butBrowseExportPath.Visible=isCanadian;
			}
			if(_labelExportPathCanada!=null) {
				_labelExportPathCanada.Visible=isCanadian;
			}
			if(_labelNotCertified!=null) {
				_labelNotCertified.Visible=isCanadian;
			}
			ShowSoftwareNumber();
		}

		///<summary>For the format Canadian, ISA08 is the practice's software number (CdaCertification.GetSoftwareNumber). A clinic's edit shows it and cannot change it.</summary>
		private void ShowSoftwareNumber() {
			if(_textSoftwareNumber==null || _labelSoftwareNumber==null) {
				return;
			}
			bool isCanadian=GetFormat()==ElectronicClaimFormat.Canadian;
			_labelSoftwareNumber.Visible=isCanadian;
			_textSoftwareNumber.Visible=isCanadian;
			_textSoftwareNumber.ReadOnly=ClinicNum!=0;
			label5.Visible=!isCanadian;
			textISA08.Visible=!isCanadian;
			label21.Visible=!isCanadian;
			bool isLocationShown=!isCanadian && comboCommBridge.GetSelected<EclaimsCommBridge>()!=EclaimsCommBridge.OpenPmsApi;
			label2.Visible=isLocationShown;
			textLocationID.Visible=isLocationShown;
		}

		///<summary>False, having said why. None at all may be saved: nothing is sent then, and the send says so.</summary>
		private bool IsSoftwareNumberValid() {
			if(GetFormat()!=ElectronicClaimFormat.Canadian || textISA08.Text.Trim()=="" || CdaCertification.GetSoftwareNumber(textISA08.Text)!="") {
				return true;
			}
			MessageBox.Show(this,Lan.g("Canadian",CdaCertification.TextSoftwareNumberInvalid));
			_textSoftwareNumber?.Focus();
			return false;
		}

		private void butBrowseExportPath_Click(object? sender,EventArgs e) {
			using FolderBrowserDialog folderBrowserDialog=new FolderBrowserDialog();
			folderBrowserDialog.SelectedPath=textExportPath.Text;
			if(folderBrowserDialog.ShowDialog()==DialogResult.OK) {
				textExportPath.Text=folderBrowserDialog.SelectedPath;
			}
		}
	}
}
