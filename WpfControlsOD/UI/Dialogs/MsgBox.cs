using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>The program's message box with OK/Cancel or Yes/No, translated or not. THEMED-MSGBOX (docs/specs/themed-message-box.md, section 4):
	///it shows the program's themed box (UiMessageBox, owned by the active window as WPF's box was), not WPF's.</summary>
	public class MsgBox {

		#region Translated
		///<summary>Automates the language translation of the entire string. Do NOT use if the text could be variable in any way.</summary>
		public static void Show(object sender,string text,string titleBarText="") {
			UiMessageBox.Show(Lans.g(sender.GetType().Name,text),Lans.g(sender.GetType().Name,titleBarText));
		}

		///<summary>Automates the language translation of the entire string. Do NOT use if the text could be variable in any way. Returns true if result is OK or Yes.</summary>
		public static bool Show(object sender,MsgBoxButtons buttons,string question,string titleBarText="") {
			switch(buttons) {
				case MsgBoxButtons.OKCancel:
					return UiMessageBox.Show(Lans.g(sender.GetType().Name,question),Lans.g(sender.GetType().Name,titleBarText),MessageBoxButton.OKCancel)==MessageBoxResult.OK;
				case MsgBoxButtons.YesNo:
					return UiMessageBox.Show(Lans.g(sender.GetType().Name,question),Lans.g(sender.GetType().Name,titleBarText),MessageBoxButton.YesNo)==MessageBoxResult.Yes;
				default:
					return false;
			}
		}

		///<summary>The same with No, or Cancel, as the default button: for a question whose Yes does something a second time (a payment, a charge, something that was sent) or that can't be undone, so that Enter pressed in passing does no
		///harm. QuestionDefaultTests holds the questions to it.</summary>
		public static bool ShowDefaultNo(object sender,MsgBoxButtons buttons,string question) {
			return ShowDefaultNo(buttons,Lans.g(sender.GetType().Name,question));
		}
		#endregion Translated

		#region Not Translated
		///<summary>Use this when you don't want automatic language translation.  Any substrings that need translation should be wrapped with Lan.g().</summary>
		public static void Show(string text) {
			UiMessageBox.Show(text);
		}

		///<summary>No language translation. Returns true if result is OK or Yes.</summary>
		public static bool Show(MsgBoxButtons buttons,string question,string titleBarText="") {
			switch(buttons) {
				case MsgBoxButtons.OKCancel:
					return UiMessageBox.Show(question,titleBarText,MessageBoxButton.OKCancel)==MessageBoxResult.OK;
				case MsgBoxButtons.YesNo:
					return UiMessageBox.Show(question,titleBarText,MessageBoxButton.YesNo)==MessageBoxResult.Yes;
				default:
					return false;
			}
		}

		///<summary>No language translation. As the other ShowDefaultNo.</summary>
		public static bool ShowDefaultNo(MsgBoxButtons buttons,string question) {
			bool isYesNo=buttons==MsgBoxButtons.YesNo;
			System.Windows.Forms.DialogResult dialogResult=UiMessageBox.Show(question,"",isYesNo ? System.Windows.Forms.MessageBoxButtons.YesNo : System.Windows.Forms.MessageBoxButtons.OKCancel,
				System.Windows.Forms.MessageBoxIcon.None,System.Windows.Forms.MessageBoxDefaultButton.Button2);
			return dialogResult==(isYesNo ? System.Windows.Forms.DialogResult.Yes : System.Windows.Forms.DialogResult.OK);
		}
		#endregion Not Translated
	}

	///<summary></summary>
	public enum MsgBoxButtons {
		///<summary></summary>
		OKCancel,
		///<summary></summary>
		YesNo
	}
}
