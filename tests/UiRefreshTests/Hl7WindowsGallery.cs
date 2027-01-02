// The gallery of HL7-WINDOWS (docs/port-notes/HL7-WINDOWS.md): HL7 Def Edit over TCP/IP, with a folder and with a laboratory's SFTP server, and HL7 Message Edit on messages that failed, as FitGallery draws them.
// FitGallery runs no Load and has no database, so the states hl7-* give the boxes fictional values (addresses kept for documentation, example.com, 555-01xx) and HL7 Def Edit a fictional definition, by which its own code shows what belongs to it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace UiRefreshTests {
	public static class Hl7WindowsGallery {
		public static void Prepare(Control root,string window,string state) {
			if(!state.StartsWith("hl7-",StringComparison.Ordinal)) {
				return;
			}
			Form form=root as Form ?? root.FindForm() ?? throw new InvalidOperationException(window+" has no form.");
			void Text(string name,string text) => Get(form,name).Text=text;
			void Show(bool isVisible,params string[] arrayNames) => arrayNames.ToList().ForEach(x => Get(form,x).Visible=isVisible);
			if(window=="OpenPmsDental.FormHL7MsgEdit") {
				bool isOut=state=="hl7-out-failed";
				Text("textHL7MsgNum","4127");
				Text("textDateTStamp","1/4/2027 9:42:10 AM");
				Text("textPatient","Example, Jane Q");
				Text("textHL7Status",isOut ? "Not Sent" : "Not Processed");
				Text("textAptNum","90601");
				Text("textNote",isOut ? "The other program refused the message five times." : "Could not process HL7 message.  It is not known who the patient is: 2 patients have the name and birth date in this message, and no number in it says which one.  Nothing was changed.");
				Text("textMsgTxt",string.Join("\r\n",isOut ? @"MSH|^~\&|^1.2.3.4^HL7||Example System||20270104094210||SIU^S13^SIU_S12|1|P|2.6" : @"MSH|^~\&|Example System||Open PMS||20270104094210||ADT^A08^ADT_A01|1|P|2.6",
					"PID|1|||Example^Jane^Q||********|F||2106-3^White^CDCREC|1 Old St^^Salem^OR^97301||^PRN^PH^^^503^5550101"));
				Text("butRetry",isOut ? "Send Again" : "Process Again");
				Show(true,"butRetry");
				return;
			}
			if(window=="OpenPmsDental.FormHL7Msgs") {//"hl7-list", or "hl7-list-before" with the names and widths that the list had in 1.0.5
				bool isBefore=state=="hl7-list-before";
				OpenPmsDental.UI.GridOD gridOD=(OpenPmsDental.UI.GridOD)Get(form,"gridMain");
				gridOD.BeginUpdate();
				gridOD.Columns.Clear();
				gridOD.ListGridRows.Clear();
				foreach((string heading,int width) in new[] { ("DateTime",180),("Patient",170),("AptNum",60),("Status",isBefore ? 75 : 90),("Note",isBefore ? 400 : 385) }) {
					gridOD.Columns.Add(new OpenPmsDental.UI.GridColumn(heading,width));
				}
				int minute=42;
				foreach(HL7MessageStatus hL7MessageStatus in Enum.GetValues(typeof(HL7MessageStatus))) {
					OpenPmsDental.UI.GridRow gridRow=new OpenPmsDental.UI.GridRow();
					foreach(string text in new[] { "1/4/2027 9:"+minute+":10 AM","Jane Example","90601",isBefore ? hL7MessageStatus.ToString() : OpenPmsDental.Hl7InterfaceL.GetTextOfStatus(hL7MessageStatus),
						hL7MessageStatus==HL7MessageStatus.OutFailed ? "The other program refused the message five times."
							: hL7MessageStatus==HL7MessageStatus.InFailed ? "Could not process HL7 message.  It is not known who the patient is." : "" })
					{
						gridRow.Cells.Add(text);
					}
					gridOD.ListGridRows.Add(gridRow);
					minute++;
				}
				gridOD.EndUpdate();
				return;
			}
			if(window!="OpenPmsDental.FormHL7DefEdit") {
				return;
			}
			ModeTxHL7 modeTx=state=="hl7-tcp" ? ModeTxHL7.TcpIp : state=="hl7-folder" ? ModeTxHL7.File : ModeTxHL7.Sftp;
			HL7Def hL7Def=new HL7Def { Description="Example System",InternalType=HL7InternalType.HL7v2_6,IsEnabled=true,ModeTx=modeTx,IncomingPort="5845",OutgoingIpPort="192.0.2.23:5846",
				IncomingFolder=@"\\server\messages\in",OutgoingFolder=@"\\server\messages\out" };
			if(modeTx==ModeTxHL7.Sftp) {
				hL7Def.Description="Example Laboratory";
				hL7Def.InternalType=HL7InternalType.MedLabv2_3;
				hL7Def.SftpInSocket="lab.example.com:22";
				hL7Def.IncomingFolder="./results";
				Text("textSftpUsername","practice1");
			}
			((OpenPmsDental.FormHL7DefEdit)form).HL7DefCur=hL7Def;
			Text("textDescription",hL7Def.Description);
			Text("textInternalType",hL7Def.InternalType.ToString());
			Text("textFieldSep","|");
			Text("textRepSep","~");
			Text("textCompSep","^");
			Text("textSubcompSep","&");
			Text("textEscChar",@"\");
			Text("textExchange",modeTx==ModeTxHL7.File ? "Not running. Last contact: 12/30/2026 4:15 PM. The folder \\\\server\\messages\\in cannot be reached: the computer does not answer, or the OpenPMS API's account may not open it."
				: "Running. Last contact: 1/4/2027 9:42 AM.");
			((OpenPmsDental.UI.CheckBox)Get(form,"checkEnabled")).Checked=true;
			OpenPmsDental.UI.ComboBox comboModeTx=(OpenPmsDental.UI.ComboBox)Get(form,"comboModeTx");
			Enum.GetNames(typeof(ModeTxHL7)).ToList().ForEach(x => comboModeTx.Items.Add(x));
			comboModeTx.SetSelected((int)modeTx);//the window then shows what belongs to this way, by its own code
			if(modeTx==ModeTxHL7.TcpIp) {//as with an API that exchanges the messages
				Text("textAllowedAddresses","192.0.2.23, 192.0.2.24");
				Show(true,"labelAllowedAddresses","textAllowedAddresses","labelAllowedAddressesEx");
			}
		}

		private static Control Get(Form form,string name) {
			return form.Controls.Find(name,true).FirstOrDefault()??throw new InvalidOperationException(form.Name+" has no "+name+".");
		}
	}
}
