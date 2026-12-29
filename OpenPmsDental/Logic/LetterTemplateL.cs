// READS-FILES (docs/specs/api-practice-files.md): templates of letters that are kept by the server and open in a word processor on this computer.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	///<summary>Every session belongs to the window's thread; only their saves come from another.</summary>
	public static class LetterTemplateL {
		private const string LAN="LetterTemplates";
		private static readonly List<LetterTemplateEditSession> _listSessions=new List<LetterTemplateEditSession>();
		private static Form? _formMain;

		///<summary>The path of the working copy, for the word processor. A template that is open already is that copy again.</summary>
		public static string StartEdit(string templateName,byte[] bytesTemplate,LetterMergeFiles letterMergeFiles,string? root=null) {
			LetterTemplateEditSession? letterTemplateEditSession=_listSessions.Find(x => x.TemplateName==templateName);
			if(letterTemplateEditSession!=null) {
				if(letterTemplateEditSession.IsOpenInEditor()) {
					letterMergeFiles.Dispose();
					return letterTemplateEditSession.WorkingFilePath;
				}
				End(letterTemplateEditSession);
			}
			letterTemplateEditSession=new LetterTemplateEditSession(templateName,bytesTemplate,letterMergeFiles,root);
			Watch(letterTemplateEditSession);
			return letterTemplateEditSession.WorkingFilePath;
		}

		private static void Watch(LetterTemplateEditSession letterTemplateEditSession) {
			WatchProgramClosing();
			letterTemplateEditSession.Saved+=LetterTemplateEditSession_Saved;
			letterTemplateEditSession.StartWatching();
			_listSessions.Add(letterTemplateEditSession);
		}

		private static void End(LetterTemplateEditSession letterTemplateEditSession) {
			letterTemplateEditSession.Saved-=LetterTemplateEditSession_Saved;
			_listSessions.Remove(letterTemplateEditSession);
			letterTemplateEditSession.Dispose();
		}

		private static void LetterTemplateEditSession_Saved(object? sender,LetterTemplateSavedEventArgs e) {
			if(e.Error==null) {
				return;
			}
			Form? form=_formMain??Application.OpenForms.Cast<Form>().FirstOrDefault(x => !x.IsDisposed && x.IsHandleCreated);
			LetterTemplateEditSession letterTemplateEditSession=(LetterTemplateEditSession)sender!;
			form?.BeginInvoke((Action)(() => ShowNotStored(letterTemplateEditSession,e)));
		}

		///<summary>Says why a change isn't stored, and stores it under another name when that is what helps. True when it is stored.</summary>
		private static bool ShowNotStored(LetterTemplateEditSession letterTemplateEditSession,LetterTemplateSavedEventArgs e) {
			string where="\r\n\r\n"+Lan.g(LAN,"Your change is kept on this computer:")+" "+letterTemplateEditSession.WorkingFilePath;
			while(e.CanUseOtherName) {
				if(!MsgBox.Show(MsgBoxButtons.YesNo,Lan.g(LAN,"Letter template")+" \""+letterTemplateEditSession.TemplateName+"\": "+e.Error!.Message+"\r\n\r\n"
					+Lan.g(LAN,"Store your change under another name?")))
				{
					break;
				}
				InputBox inputBox=new InputBox(Lan.g(LAN,"New file name"),
					Path.GetFileNameWithoutExtension(letterTemplateEditSession.TemplateName)+" 2"+Path.GetExtension(letterTemplateEditSession.TemplateName));
				inputBox.ShowDialog();
				if(inputBox.IsDialogCancel) {
					break;
				}
				string name=inputBox.StringResult.Trim();
				if(Path.GetExtension(name)=="") {
					name+=Path.GetExtension(letterTemplateEditSession.TemplateName);
				}
				try {
					letterTemplateEditSession.Store(name);
				}
				catch(Exception ex) when(ex is ApiException || ex is ODException || ex is IOException) {
					e=new LetterTemplateSavedEventArgs { Error=ex };
					continue;
				}
				MsgBox.Show(Lan.g(LAN,"Stored as")+" \""+name+"\". "+Lan.g(LAN,"A letter uses it when you pick that template in the letter's setup."));
				return true;
			}
			MsgBox.Show(Lan.g(LAN,"The change of the letter template")+" \""+letterTemplateEditSession.TemplateName+"\" "+Lan.g(LAN,"is not stored:")+"\r\n"+e.Error!.Message+where);
			return false;
		}

		///<summary>When Letter Merge opens: what an earlier run of the program couldn't store is offered, and what is stored is deleted.</summary>
		public static void OfferEnded(string? root=null) {
			List<LetterTemplateEnded> listLetterTemplateEndeds;
			try {
				listLetterTemplateEndeds=LetterTemplateEditSession.FindEnded(root);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				return;//the next time
			}
			foreach(LetterTemplateEnded letterTemplateEnded in listLetterTemplateEndeds) {
				if(!letterTemplateEnded.IsChanged) {
					if(letterTemplateEnded.IsOpen) {
						Watch(new LetterTemplateEditSession(letterTemplateEnded));
					}
					else {
						letterTemplateEnded.TryDelete();
					}
					continue;
				}
				if(!MsgBox.Show(MsgBoxButtons.YesNo,Lan.g(LAN,"The letter template")+" \""+letterTemplateEnded.TemplateName+"\" "
					+Lan.g(LAN,"was changed on this computer, but the change was not stored before the program was closed. Store it now?")))
				{
					if(!letterTemplateEnded.IsOpen) {
						string? folder=letterTemplateEnded.PutAside();
						MsgBox.Show(Lan.g(LAN,"The change is not stored. The file is kept here:")+"\r\n"+(folder??letterTemplateEnded.FolderPath));
					}
					continue;
				}
				LetterTemplateEditSession letterTemplateEditSession=new LetterTemplateEditSession(letterTemplateEnded);
				try {
					letterTemplateEditSession.Store();
				}
				catch(Exception ex) when(ex is ApiException || ex is ODException || ex is IOException) {
					ShowNotStored(letterTemplateEditSession,new LetterTemplateSavedEventArgs { Error=ex });
				}
				if(letterTemplateEditSession.IsOpenInEditor()) {
					Watch(letterTemplateEditSession);
				}
				else {
					letterTemplateEditSession.Dispose();
				}
			}
		}

		private static void WatchProgramClosing() {
			if(_formMain!=null) {
				return;
			}
			_formMain=Application.OpenForms.OfType<FormOpenDental>().FirstOrDefault();
			if(_formMain!=null) {
				_formMain.FormClosing+=FormMain_FormClosing;
			}
		}

		///<summary>A save that still waits is stored now. What can't be, or is saved later, is offered when Letter Merge opens the next time.</summary>
		private static void FormMain_FormClosing(object? sender,FormClosingEventArgs e) {
			if(e.Cancel) {
				return;
			}
			foreach(LetterTemplateEditSession letterTemplateEditSession in _listSessions.ToList()) {
				try {
					letterTemplateEditSession.Store();
				}
				catch(Exception ex) {
					ex.DoNothing();//the working copy stays
				}
				End(letterTemplateEditSession);
			}
		}
	}
}
