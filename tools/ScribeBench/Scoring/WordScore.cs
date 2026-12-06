// The benchmark's scoring (SCRIBE-0, docs/specs/scribing.md section 8.1): a word-level alignment of a normalised transcript with its normalised
// reference, the word-error rate, the dental-term error rate, and a bootstrap interval over clips. Unit-tested in tests\SpeechTests.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace ScribeBench {
	///<summary>The errors of one clip: substitutions, deletions and insertions against the reference's word count, and of its dental terms the
	///ones not matched exactly.</summary>
	public class ClipScore {
		public int Substitutions { get; set; }
		public int Deletions { get; set; }
		public int Insertions { get; set; }
		public int ReferenceWords { get; set; }
		public int DentalTerms { get; set; }
		public int DentalErrors { get; set; }

		public int Errors {
			get { return Substitutions+Deletions+Insertions; }
		}
	}

	public static class WordScore {
		///<summary>Aligns the hypothesis with the reference (Levenshtein over words, equal costs) and counts the errors; a dental term of the reference
		///is an error unless the alignment matches it with the same word.</summary>
		public static ClipScore Score(List<NormalWord> listReference,List<NormalWord> listHypothesis) {
			int n=listReference.Count;
			int m=listHypothesis.Count;
			int[,] cost=new int[n+1,m+1];
			for(int i=0;i<=n;i++) {
				cost[i,0]=i;
			}
			for(int j=0;j<=m;j++) {
				cost[0,j]=j;
			}
			for(int i=1;i<=n;i++) {
				for(int j=1;j<=m;j++) {
					int diagonal=cost[i-1,j-1]+(listReference[i-1].Text==listHypothesis[j-1].Text ? 0 : 1);
					cost[i,j]=Math.Min(diagonal,Math.Min(cost[i-1,j]+1,cost[i,j-1]+1));
				}
			}
			ClipScore clipScore=new ClipScore();
			clipScore.ReferenceWords=n;
			clipScore.DentalTerms=listReference.Count(x => x.IsDental);
			int a=n;
			int b=m;
			while(a>0 || b>0) {
				if(a>0 && b>0) {
					bool isSame=listReference[a-1].Text==listHypothesis[b-1].Text;
					if(cost[a,b]==cost[a-1,b-1]+(isSame ? 0 : 1)) {
						if(!isSame) {
							clipScore.Substitutions++;
							if(listReference[a-1].IsDental) {
								clipScore.DentalErrors++;
							}
						}
						a--;
						b--;
						continue;
					}
				}
				if(a>0 && cost[a,b]==cost[a-1,b]+1) {
					clipScore.Deletions++;
					if(listReference[a-1].IsDental) {
						clipScore.DentalErrors++;
					}
					a--;
					continue;
				}
				clipScore.Insertions++;
				b--;
			}
			return clipScore;
		}

		///<summary>All errors over all reference words of the clips.</summary>
		public static double GetWordErrorRate(IList<ClipScore> listScores) {
			int words=listScores.Sum(x => x.ReferenceWords);
			return words==0 ? 0 : (double)listScores.Sum(x => x.Errors)/words;
		}

		///<summary>All dental-term errors over all dental terms of the clips.</summary>
		public static double GetDentalErrorRate(IList<ClipScore> listScores) {
			int terms=listScores.Sum(x => x.DentalTerms);
			return terms==0 ? 0 : (double)listScores.Sum(x => x.DentalErrors)/terms;
		}

		///<summary>The 95% bootstrap interval of a rate over clips: the clips resampled with replacement, the rate of each sample, the 2.5th and 97.5th
		///percentiles. The seed is fixed, so a run gives the same interval each time.</summary>
		public static (double Low,double High) GetBootstrapInterval(IList<ClipScore> listScores,Func<IList<ClipScore>,double> funcRate,int samples=2000,
			int seed=20261129)
		{
			if(listScores.Count==0) {
				return (0,0);
			}
			Random random=new Random(seed);
			double[] arrayRates=new double[samples];
			ClipScore[] arraySample=new ClipScore[listScores.Count];
			for(int s=0;s<samples;s++) {
				for(int i=0;i<arraySample.Length;i++) {
					arraySample[i]=listScores[random.Next(listScores.Count)];
				}
				arrayRates[s]=funcRate(arraySample);
			}
			Array.Sort(arrayRates);
			return (arrayRates[(int)(samples*0.025)],arrayRates[Math.Min(samples-1,(int)(samples*0.975))]);
		}
	}
}
