// SCRIBE-3 (docs/port-notes/SCRIBE-3.md, "After the review"): where a text differs from the one before, so that a mark goes with its own words and only what was
// changed counts as changed: typing is one place; a text put in whole (kept from an earlier window, pasted back) is compared sentence by sentence, then
// word by word. No window; nothing is logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>LengthOld characters at Start of the text before became LengthNew characters.</summary>
	internal readonly struct TextChange {
		public readonly int Start;
		public readonly int LengthOld;
		public readonly int LengthNew;

		public TextChange(int start,int lengthOld,int lengthNew) {
			Start=start;
			LengthOld=lengthOld;
			LengthNew=lengthNew;
		}
	}

	internal static class TextChanges {
		///<summary>More pairs than this are not compared: the two parts then count as one change.</summary>
		private const long _maxPairs=4000000;
		private static readonly Regex _regexWord=new Regex(@"\S+",RegexOptions.CultureInvariant);

		///<summary>A part of both texts.</summary>
		private readonly struct Part {
			public readonly int StartOld;
			public readonly int EndOld;
			public readonly int StartNew;
			public readonly int EndNew;

			public Part(int startOld,int endOld,int startNew,int endNew) {
				StartOld=startOld;
				EndOld=endOld;
				StartNew=startNew;
				EndNew=endNew;
			}
		}

		///<summary>The changes in the order of the text before; none for the same text.</summary>
		public static List<TextChange> Get(string textOld,string textNew) {
			List<Part> listParts=Trim(textOld,textNew,new Part(0,textOld.Length,0,textNew.Length));
			if(listParts.Count>0 && listParts[0].StartOld<listParts[0].EndOld && listParts[0].StartNew<listParts[0].EndNew
				&& (HasWords(textOld,listParts[0].StartOld,listParts[0].EndOld) || HasWords(textNew,listParts[0].StartNew,listParts[0].EndNew)))
			{
				//More than typing. The whole texts again: where two sentences end alike, what both texts begin and end with does not say which one was changed.
				listParts=Compare(textOld,textNew,new Part(0,textOld.Length,0,textNew.Length),TextSentences.Split)
					.SelectMany(x => Compare(textOld,textNew,x,y => _regexWord.Matches(y).Select(z => (z.Index,z.Length)).ToList()))
					.SelectMany(x => Trim(textOld,textNew,x)).ToList();
			}
			return listParts.Select(x => new TextChange(x.StartOld,x.EndOld-x.StartOld,x.EndNew-x.StartNew)).ToList();
		}

		///<summary>More than a word lies in it.</summary>
		private static bool HasWords(string text,int start,int end) {
			return text.AsSpan(start,end-start).Trim().IndexOfAny(" \t\r\n")>=0;
		}

		///<summary>Without what both begin and end with; none when nothing is left.</summary>
		private static List<Part> Trim(string textOld,string textNew,Part part) {
			int startOld=part.StartOld;
			int startNew=part.StartNew;
			int endOld=part.EndOld;
			int endNew=part.EndNew;
			while(startOld<endOld && startNew<endNew && textOld[startOld]==textNew[startNew]) {
				startOld++;
				startNew++;
			}
			while(startOld<endOld && startNew<endNew && textOld[endOld-1]==textNew[endNew-1]) {
				endOld--;
				endNew--;
			}
			return startOld==endOld && startNew==endNew ? new List<Part>() : new List<Part> { new Part(startOld,endOld,startNew,endNew) };
		}

		///<summary>What lies between the pieces (sentences, or words) both parts have in the same order.</summary>
		private static List<Part> Compare(string textOld,string textNew,Part part,Func<string,List<(int start,int length)>> funcSplit) {
			string partOld=textOld.Substring(part.StartOld,part.EndOld-part.StartOld);
			string partNew=textNew.Substring(part.StartNew,part.EndNew-part.StartNew);
			List<(int start,int length)> listOld=funcSplit(partOld);
			List<(int start,int length)> listNew=funcSplit(partNew);
			List<Part> listParts=new List<Part>();
			int endOld=0;
			int endNew=0;
			foreach((int indexOld,int indexNew) in GetCommon(listOld.Select(x => partOld.Substring(x.start,x.length)).ToList(),
				listNew.Select(x => partNew.Substring(x.start,x.length)).ToList()))
			{
				listParts.Add(new Part(part.StartOld+endOld,part.StartOld+listOld[indexOld].start,part.StartNew+endNew,part.StartNew+listNew[indexNew].start));
				endOld=listOld[indexOld].start+listOld[indexOld].length;
				endNew=listNew[indexNew].start+listNew[indexNew].length;
			}
			listParts.Add(new Part(part.StartOld+endOld,part.EndOld,part.StartNew+endNew,part.EndNew));
			return listParts;
		}

		///<summary>The longest run of pieces both lists have in the same order, others between them; none for lists too long to compare.</summary>
		public static List<(int indexOld,int indexNew)> GetCommon(IReadOnlyList<string> listOld,IReadOnlyList<string> listNew) {
			List<(int indexOld,int indexNew)> listCommon=new List<(int indexOld,int indexNew)>();
			if((long)(listOld.Count+1)*(listNew.Count+1)>_maxPairs) {
				return listCommon;
			}
			ushort[,] arrayLengths=new ushort[listOld.Count+1,listNew.Count+1];//of the run from here to the end
			for(int i=listOld.Count-1;i>=0;i--) {
				for(int j=listNew.Count-1;j>=0;j--) {
					arrayLengths[i,j]=string.Equals(listOld[i],listNew[j],StringComparison.Ordinal) ? (ushort)(arrayLengths[i+1,j+1]+1)
						: Math.Max(arrayLengths[i+1,j],arrayLengths[i,j+1]);
				}
			}
			for(int i=0,j=0;i<listOld.Count && j<listNew.Count;) {
				if(string.Equals(listOld[i],listNew[j],StringComparison.Ordinal)) {
					listCommon.Add((i++,j++));
				}
				else if(arrayLengths[i+1,j]>=arrayLengths[i,j+1]) {
					i++;
				}
				else {
					j++;
				}
			}
			return listCommon;
		}
	}
}
