// SCRIBE-3 (docs/specs/scribing.md, section 7; docs/port-notes/SCRIBE-3.md): an auto note filled without its windows. Build reads the auto note as
// composing it does (FrmAutoNoteCompose): a prompt the practice does not have stays as text, and a response that names an auto note brings that note with
// its own prompts. Fill puts the answers in: an answered prompt is replaced by its answer, one with no answer stays as the auto note has it, for staff to
// fill with Edit Auto Note, and the built-in Completed Procedures prompt, which is no blank, is filled from the note's procedures. An answer is never read
// again for prompts. No window; it reads the caches of auto notes and prompts, and the database for a procedure's line, so call it on a background thread.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness {
	public enum AutoNoteBlankKind {
		Text,
		OneResponse,
		MultiResponse,
	}

	///<summary>One prompt at one place of an auto note, or of an auto note one of its responses brings in.</summary>
	public sealed class AutoNoteBlank {
		///<summary>The prompt's name, as Available Prompts lists it.</summary>
		public string Descript { get; }
		///<summary>What the prompt asks staff.</summary>
		public string Label { get; }
		public AutoNoteBlankKind Kind { get; }
		///<summary>The practice's responses, in its order; empty for Text.</summary>
		public IReadOnlyList<string> Options { get; }
		///<summary>The one response prompt whose response brought this blank's auto note in; null at the top.</summary>
		public AutoNoteBlank? Parent { get; }
		///<summary>That response, "" at the top.</summary>
		public string ParentOption { get; }
		///<summary>What the note has before it on its line, to tell the same prompt at two places apart.</summary>
		public string TextBefore { get; }
		internal Dictionary<string,AutoNotePart> DictParts { get; }=new Dictionary<string,AutoNotePart>(StringComparer.Ordinal);

		internal AutoNoteBlank(AutoNoteControl autoNoteControl,AutoNoteBlankKind autoNoteBlankKind,AutoNoteBlank? autoNoteBlankParent,string parentOption,
			string textBefore)
		{
			Descript=autoNoteControl.Descript??"";
			Label=autoNoteControl.ControlLabel??"";
			Kind=autoNoteBlankKind;
			Options=autoNoteBlankKind==AutoNoteBlankKind.Text ? Array.Empty<string>() : AutoNoteControls.GetOptions(autoNoteControl);
			Parent=autoNoteBlankParent;
			ParentOption=parentOption;
			TextBefore=textBefore;
		}
	}

	///<summary>An auto note's text and where its blanks are in it.</summary>
	internal sealed class AutoNotePart {
		public string Text { get; }
		public List<(int start,int length,AutoNoteBlank blank)> ListBlanks { get; }=new List<(int,int,AutoNoteBlank)>();

		public AutoNotePart(string text) {
			Text=text;
		}
	}

	///<summary>Where a blank came to be in the filled text.</summary>
	public sealed class AutoNoteSpan {
		public AutoNoteBlank Blank { get; }
		public int Start { get; }
		public int Length { get; }
		///<summary>It had no answer: its prompt is still there.</summary>
		public bool IsOpen { get; }

		public AutoNoteSpan(AutoNoteBlank autoNoteBlank,int start,int length,bool isOpen) {
			Blank=autoNoteBlank;
			Start=start;
			Length=length;
			IsOpen=isOpen;
		}
	}

	public sealed class AutoNoteFilled {
		public string Text { get; }
		public IReadOnlyList<AutoNoteSpan> Spans { get; }

		public AutoNoteFilled(string text,IReadOnlyList<AutoNoteSpan> listSpans) {
			Text=text;
			Spans=listSpans;
		}
	}

	///<summary>An auto note read for filling. Immutable once built.</summary>
	public sealed class AutoNoteTemplate {
		///<summary>Auto notes in auto notes are read this deep; a response further down still brings its note in, with its prompts left open.</summary>
		public const int MaxDepth=4;
		///<summary>The most blanks read, for the same reason.</summary>
		public const int MaxBlanks=300;
		private readonly AutoNotePart _autoNotePart;
		public long AutoNoteNum { get; }
		public string Name { get; }
		///<summary>The auto note's own blanks in its order, then those of the notes its responses bring in, level by level.</summary>
		public IReadOnlyList<AutoNoteBlank> Blanks { get; }

		private AutoNoteTemplate(AutoNote autoNote,AutoNotePart autoNotePart,IReadOnlyList<AutoNoteBlank> listBlanks) {
			AutoNoteNum=autoNote.AutoNoteNum;
			Name=autoNote.AutoNoteName??"";
			_autoNotePart=autoNotePart;
			Blanks=listBlanks;
		}

		public static AutoNoteTemplate Build(AutoNote autoNote) {
			List<AutoNoteBlank> listBlanks=new List<AutoNoteBlank>();
			Queue<(AutoNoteBlank blank,int depth,string[] arrayNames)> queueBlanks=new Queue<(AutoNoteBlank,int,string[])>();
			string[] arrayNamesTop={ autoNote.AutoNoteName??"" };
			AutoNotePart ReadPart(string text,AutoNoteBlank? blankParent,string option,int depth,string[] arrayNames) {
				AutoNotePart autoNotePart=new AutoNotePart(GetText(text));
				foreach(Match match in AutoNoteControls.GetPrompts(autoNotePart.Text)) {
					AutoNoteControl? autoNoteControl=AutoNoteControls.GetByDescript(AutoNoteControls.GetPromptName(match.Value));
					if(listBlanks.Count>=MaxBlanks || autoNoteControl==null
						|| !Enum.TryParse(autoNoteControl.ControlType,out AutoNoteBlankKind autoNoteBlankKind) || !Enum.IsDefined(autoNoteBlankKind))
					{
						continue;//it stays in the text as it is
					}
					int startLine=autoNotePart.Text.LastIndexOf('\n',match.Index)+1;
					AutoNoteBlank autoNoteBlank=new AutoNoteBlank(autoNoteControl,autoNoteBlankKind,blankParent,option,
						autoNotePart.Text.Substring(startLine,match.Index-startLine));
					autoNotePart.ListBlanks.Add((match.Index,match.Length,autoNoteBlank));
					listBlanks.Add(autoNoteBlank);
					queueBlanks.Enqueue((autoNoteBlank,depth,arrayNames));
				}
				return autoNotePart;
			}
			AutoNotePart autoNotePartTop=ReadPart(autoNote.MainText??"",null,"",1,arrayNamesTop);
			while(queueBlanks.Count>0) {
				(AutoNoteBlank blank,int depth,string[] arrayNames)=queueBlanks.Dequeue();
				if(blank.Kind!=AutoNoteBlankKind.OneResponse || depth>=MaxDepth) {
					continue;
				}
				foreach(string option in blank.Options) {
					string name=AutoNotes.GetAutoNoteName(option);
					if(name=="" || arrayNames.Contains(name) || blank.DictParts.ContainsKey(option)) {
						continue;//a note that brings itself in is not read again
					}
					blank.DictParts[option]=ReadPart(AutoNotes.GetNestedText(name),blank,option,depth+1,arrayNames.Append(name).ToArray());
				}
			}
			return new AutoNoteTemplate(autoNote,autoNotePartTop,listBlanks);
		}

		///<summary>New lines as Windows'.</summary>
		private static string GetText(string text) {
			return text.Replace("\r\n","\n").Replace('\r','\n').Replace("\n","\r\n");
		}

		///<summary>funcAnswer: a blank's answer, null or "" for none: a Text's text, one of a OneResponse's Options, a MultiResponse's joined as
		///GetMultiAnswer does. An answer is put in as it is. listProcedures: those attached to the note being written, for the Completed Procedures prompt
		///(AutoNoteProcedures.FillForProcedures); null for a note that is not a procedure's.</summary>
		public AutoNoteFilled Fill(Func<AutoNoteBlank,string?> funcAnswer,List<Procedure>? listProcedures) {
			StringBuilder stringBuilder=new StringBuilder();
			List<AutoNoteSpan> listSpans=new List<AutoNoteSpan>();
			void AddPart(AutoNotePart autoNotePart) {
				int done=0;
				foreach((int start,int length,AutoNoteBlank blank) in autoNotePart.ListBlanks) {
					stringBuilder.Append(AutoNoteProcedures.FillForProcedures(autoNotePart.Text.Substring(done,start-done),listProcedures));
					done=start+length;
					string answer=funcAnswer(blank)??"";
					int startSpan=stringBuilder.Length;
					if(answer=="") {
						stringBuilder.Append(autoNotePart.Text,start,length);
						listSpans.Add(new AutoNoteSpan(blank,startSpan,length,isOpen:true));
						continue;
					}
					string nameNested=blank.Kind==AutoNoteBlankKind.OneResponse ? AutoNotes.GetAutoNoteName(answer) : "";
					if(nameNested=="") {
						stringBuilder.Append(answer);
						listSpans.Add(new AutoNoteSpan(blank,startSpan,answer.Length,isOpen:false));
						continue;
					}
					string response=AutoNotes.GetResponseText(answer);
					stringBuilder.Append(response);
					int indexSpan=listSpans.Count;
					if(!blank.DictParts.TryGetValue(answer,out AutoNotePart? autoNotePartNested)) {
						autoNotePartNested=new AutoNotePart(GetText(AutoNotes.GetNestedText(nameNested)));
					}
					AddPart(autoNotePartNested);
					//The response is what was chosen; without words of its own, the note it brought in.
					int lengthSpan=response.TrimEnd().Length>0 ? response.TrimEnd().Length : stringBuilder.Length-startSpan;
					listSpans.Insert(indexSpan,new AutoNoteSpan(blank,startSpan,lengthSpan,isOpen:false));
				}
				stringBuilder.Append(AutoNoteProcedures.FillForProcedures(autoNotePart.Text.Substring(done),listProcedures));
			}
			AddPart(_autoNotePart);
			return new AutoNoteFilled(stringBuilder.ToString(),listSpans);
		}

		///<summary>Several responses as the prompt's window gives them: in the practice's order, with a comma.</summary>
		public static string GetMultiAnswer(AutoNoteBlank autoNoteBlank,IReadOnlyCollection<string> listChosen) {
			return string.Join(", ",autoNoteBlank.Options.Where(x => listChosen.Contains(x)));
		}
	}
}
