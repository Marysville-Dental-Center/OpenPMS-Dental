// A model of a mouth: the chart of one exam as the perio reader sees it, with the two advance sequences of the Perio Chart, skipped teeth and implants, and what
// was entered. GridPathTests compares it with the program's own grid. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	public class Mouth:IPerioPath {
		private readonly bool _isFacialsFirst;
		private readonly HashSet<int> _hashSetSkipped;
		private readonly Dictionary<PerioSequenceType,List<PerioSite>> _dictPaths=new Dictionary<PerioSequenceType,List<PerioSite>>();
		public readonly Dictionary<PerioSite,int> Values=new Dictionary<PerioSite,int>();
		public readonly Dictionary<PerioSite,BleedingFlags> Flags=new Dictionary<PerioSite,BleedingFlags>();

		public PerioSite? Current { get; set; }
		public bool IsThreeAtATime { get; set; }

		///<summary>Missing teeth without an implant are skipped, as FormPerio.GetSkippedTeeth does when implants are not treated as missing.</summary>
		public Mouth(bool isFacialsFirst=false,int[]? missing=null,int[]? implants=null) {
			_isFacialsFirst=isFacialsFirst;
			_hashSetSkipped=new HashSet<int>((missing??Array.Empty<int>()).Except(implants??Array.Empty<int>()));
			Current=GetPath(PerioSequenceType.Probing).FirstOrDefault(x => !IsSkipped(x.Tooth));
		}

		///<summary>All the sites of a row in the order readings are entered, skipped teeth included.</summary>
		public List<PerioSite> GetPath(PerioSequenceType row) {
			if(_dictPaths.TryGetValue(row,out List<PerioSite>? listCached)) {
				return listCached;
			}
			List<PerioSite> listPerioSites=new List<PerioSite>();
			//tooth from, tooth to, facial, toward the patient's left
			(int,int,bool,bool)[] arraySections=_isFacialsFirst
				? new[] { (1,16,true,true),(17,32,true,false),(32,17,false,true),(16,1,false,false) }
				: new[] { (1,16,true,true),(16,1,false,false),(32,17,true,true),(17,32,false,false) };
			foreach((int from,int to,bool isFacial,bool isTowardLeft) in arraySections) {
				for(int tooth=from;from<to ? tooth<=to : tooth>=to;tooth+=from<to ? 1 : -1) {
					if(row==PerioSequenceType.Mobility) {
						if(isFacial) {
							listPerioSites.Add(new PerioSite(tooth,PerioSurf.B,row));
						}
						continue;
					}
					if(row==PerioSequenceType.MGJ && !isFacial && tooth<=16) {
						continue;
					}
					//The patient's right half has the distal site on the outside, which is the chart's left.
					bool isRightHalf=tooth<=8 || tooth>=25;
					bool isDistalFirst=isRightHalf==isTowardLeft;
					PerioSurf surfDistal=isFacial ? PerioSurf.DB : PerioSurf.DL;
					PerioSurf surfMesial=isFacial ? PerioSurf.MB : PerioSurf.ML;
					listPerioSites.Add(new PerioSite(tooth,isDistalFirst ? surfDistal : surfMesial,row));
					listPerioSites.Add(new PerioSite(tooth,isFacial ? PerioSurf.B : PerioSurf.L,row));
					listPerioSites.Add(new PerioSite(tooth,isDistalFirst ? surfMesial : surfDistal,row));
				}
			}
			_dictPaths[row]=listPerioSites;
			return listPerioSites;
		}

		public PerioSite? GetFirst(int tooth,bool isFacial,PerioSequenceType row) {
			int index=GetPath(row).FindIndex(x => x.Tooth==tooth && x.IsFacial==isFacial);
			return index==-1 ? (PerioSite?)null : GetPath(row)[index];
		}

		public PerioSite? GetNext(PerioSite perioSite) {
			return GetStep(perioSite,1);
		}

		public PerioSite? GetPrevious(PerioSite perioSite) {
			return GetStep(perioSite,-1);
		}

		private PerioSite? GetStep(PerioSite perioSite,int step) {
			List<PerioSite> listPerioSites=GetPath(perioSite.Row);
			for(int i=listPerioSites.IndexOf(perioSite)+step;i>=0 && i<listPerioSites.Count;i+=step) {
				if(!IsSkipped(listPerioSites[i].Tooth)) {
					return listPerioSites[i];
				}
			}
			return null;
		}

		///<summary>On the screen the patient's right is on the left.</summary>
		public PerioSite? GetBeside(PerioSite perioSite,bool isRight) {
			bool isPathToRight=GetPath(perioSite.Row).Count>0 && (perioSite.IsFacial ? (perioSite.Tooth<=16 || !_isFacialsFirst) : (perioSite.Tooth>16 && _isFacialsFirst));
			return isPathToRight==isRight ? GetNext(perioSite) : GetPrevious(perioSite);
		}

		public PerioSite? GetFirstEmpty() {
			List<PerioSite> listPerioSites=GetPath(PerioSequenceType.Probing).FindAll(x => !IsSkipped(x.Tooth) && GetReading(x)==null);
			return listPerioSites.Count==0 ? (PerioSite?)null : listPerioSites[0];
		}

		public bool IsSkipped(int tooth) {
			return _hashSetSkipped.Contains(tooth);
		}

		public int? GetReading(PerioSite perioSite) {
			return Values.TryGetValue(perioSite,out int value) ? value : (int?)null;
		}

		public BleedingFlags GetFlags(PerioSite perioSite) {
			return Flags.TryGetValue(perioSite,out BleedingFlags flags) ? flags : BleedingFlags.None;
		}

		///<summary>Does what the window does with an answer.</summary>
		public void Apply(PerioReading perioReading) {
			foreach(PerioAction perioAction in perioReading.Actions) {
				switch(perioAction.Kind) {
					case PerioActionKind.Reading:
						Assert.IsFalse(IsSkipped(perioAction.Site.Tooth),"A reading on a skipped tooth: "+perioAction);
						Assert.IsTrue(GetPath(perioAction.Site.Row).Contains(perioAction.Site),"A reading where the chart has no cell: "+perioAction);
						Values[perioAction.Site]=perioAction.Value;
						break;
					case PerioActionKind.Clear:
						Values.Remove(perioAction.Site);
						break;
					case PerioActionKind.Flag:
						Assert.AreEqual(PerioSequenceType.Probing,perioAction.Site.Row,"Flags are of probing sites.");
						Flags[perioAction.Site]=perioAction.IsOn ? GetFlags(perioAction.Site)|perioAction.Flag : GetFlags(perioAction.Site)&~perioAction.Flag;
						break;
					case PerioActionKind.Skip:
						if(perioAction.IsOn) {
							_hashSetSkipped.Add(perioAction.Tooth);
						}
						else {
							_hashSetSkipped.Remove(perioAction.Tooth);
						}
						break;
					case PerioActionKind.Command:
						if(perioAction.Command==PerioCommand.TripletsOn || perioAction.Command==PerioCommand.TripletsOff) {
							IsThreeAtATime=perioAction.Command==PerioCommand.TripletsOn;
						}
						break;
				}
			}
			if(perioReading.Position!=null) {
				Current=perioReading.Position;
			}
		}

		///<summary>What is on the chart, in the order of the path: "3F 3-2-3/b" with x for an empty site, and the row when it is not probing. Flags are b, s, p and c
		///after the site.</summary>
		public string Describe() {
			List<string> listSides=new List<string>();
			foreach(PerioSequenceType row in new[] { PerioSequenceType.Probing,PerioSequenceType.GingMargin,PerioSequenceType.MGJ,PerioSequenceType.Furcation,
				PerioSequenceType.Mobility })
			{
				foreach(IGrouping<(int,bool),PerioSite> grouping in GetPath(row).GroupBy(x => (x.Tooth,x.IsFacial))) {
					if(grouping.All(x => GetReading(x)==null && (row!=PerioSequenceType.Probing || GetFlags(x)==BleedingFlags.None))) {
						continue;
					}
					string side=grouping.Key.Item1+(grouping.Key.Item2 ? "F" : "L");
					string rowName=row==PerioSequenceType.Probing ? "" : (row+" ");
					listSides.Add(rowName+side+" "+string.Join("-",grouping.Select(x => (GetReading(x)?.ToString()??"x")+(row==PerioSequenceType.Probing ? DescribeFlags(GetFlags(x)) : ""))));
				}
			}
			return string.Join("; ",listSides);
		}

		private static string DescribeFlags(BleedingFlags flags) {
			return ((flags & BleedingFlags.Blood)!=0 ? "b" : "")+((flags & BleedingFlags.Suppuration)!=0 ? "s" : "")+((flags & BleedingFlags.Plaque)!=0 ? "p" : "")
				+((flags & BleedingFlags.Calculus)!=0 ? "c" : "");
		}
	}

	///<summary>A reader at work on a mouth, as the window has them.</summary>
	public class Exam {
		public readonly Mouth Mouth;
		public readonly PerioReader Reader;

		public Exam(Mouth? mouth=null,ToothNumberingNomenclature numbering=ToothNumberingNomenclature.Universal,PerioReaderOptions? options=null) {
			Mouth=mouth??new Mouth();
			Reader=new PerioReader(numbering,options);
			Reader.PositionSet(0);
		}

		public PerioReading Say(string? text,bool isJoined=false) {
			PerioReading perioReading=text==null ? Reader.Lost() : Reader.Read(text,Mouth,isJoined);
			Mouth.Apply(perioReading);
			return perioReading;
		}

		///<summary>Says each, which must be read.</summary>
		public Exam Do(params string[] arrayTexts) {
			foreach(string text in arrayTexts) {
				PerioReading perioReading=Say(text);
				Assert.IsTrue(perioReading.IsRead,"Not read ("+perioReading.Reason+"): "+text);
			}
			return this;
		}

		public void Click(int tooth,PerioSurf perioSurf,PerioSequenceType row=PerioSequenceType.Probing) {
			Mouth.Current=new PerioSite(tooth,perioSurf,row);
			Reader.PositionSet(0);
		}

		///<summary>"14 MB Probing".</summary>
		public string Position {
			get {
				return Mouth.Current?.ToString()??"";
			}
		}
	}
}
