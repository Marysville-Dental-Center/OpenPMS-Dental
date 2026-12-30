// Who asked the database, judged by the stack. For tests only; it is no part of the program.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;

namespace NoDatabaseWatch {
	///<summary>In the order of the list.</summary>
	public enum QuestionKind {
		///<summary>A window or a control of the program asked, though every area that its way asks about is on.</summary>
		Window,
		///<summary>A thread of the program's own asked: no window and no test is on its stack.</summary>
		Thread,
		///<summary>As Window or Thread, but on the way there is a question about an area that the test has not switched on: with every area on, the program would perhaps not get here.</summary>
		AreaOff,
		///<summary>The test itself called a method of the program that asks: it arranges or checks, or tries that method.</summary>
		Test,
		///<summary>A window asked while nothing is read through the API: today's way. It says that the tests work with this window at all, and what it had to lose.</summary>
		Direct,
		///<summary>A window made a call of the OpenPMS API while something is read through it: with reading on, the tests came through this method. No question to the database.</summary>
		Api,
		Unclear,
	}

	public sealed class DatabaseQuestion {
		public QuestionKind Kind;
		public string Window="";
		///<summary>The first method above the connection's own classes.</summary>
		public string AskedBy="";
		public string AreasOff="";
		public string Test="";
		///<summary>From the asking method up to the window or the thread's start.</summary>
		public string Way="";

		public bool IsOfProgram {
			get {
				return Kind==QuestionKind.Window || Kind==QuestionKind.Thread;
			}
		}

		///<summary>Null for a test's own command, and while nothing is read through the API for all but the windows.</summary>
		public static DatabaseQuestion? FromStack(StackTrace stackTrace) {
			bool isAnythingRead=KnownProgram.IsAnythingRead();
			DatabaseQuestion? question=Judge(stackTrace.GetFrames().Select(x => (x.GetMethod(),x.GetILOffset())),isAnythingRead);
			return isAnythingRead || question?.Kind==QuestionKind.Direct ? question : null;
		}

		///<summary>For a call of the API: the window's method that made it. Null without one, and while nothing is read through the API.</summary>
		public static DatabaseQuestion? OfApiCall(StackTrace stackTrace) {
			if(!KnownProgram.IsAnythingRead()) {
				return null;
			}
			DatabaseQuestion? question=Judge(stackTrace.GetFrames().Select(x => (x.GetMethod(),x.GetILOffset())),isAnythingRead:false);
			if(question?.Kind!=QuestionKind.Direct) {
				return null;
			}
			return new DatabaseQuestion { Kind=QuestionKind.Api,Window=question.Window };//how the call was made does not matter
		}

		///<summary>The methods of a stack, the innermost first, each with its place (offset in its IL; below 0 when it is not known).</summary>
		public static DatabaseQuestion? Judge(IEnumerable<(MethodBase? method,int offset)> enumerableFrames,bool isAnythingRead=true) {
			DatabaseQuestion question=new DatabaseQuestion();
			List<(MethodBase method,int offset)> listOfProgram=new List<(MethodBase,int)>();
			bool isTest=false;
			foreach((MethodBase? methodBase,int offset) in enumerableFrames) {
				if(methodBase?.DeclaringType==null || methodBase.DeclaringType.Namespace==typeof(DatabaseQuestion).Namespace) {//the watch itself, also where a test has it compiled in
					continue;
				}
				Origin origin=KnownProgram.GetOrigin(methodBase.DeclaringType.Assembly);
				if(origin==Origin.Other) {
					question.Test=KnownProgram.GetName(methodBase);
					isTest=true;
					break;//what stands above it did not ask: a stand-in that answers a window's call reads the database for itself
				}
				if(origin!=Origin.Framework) {
					listOfProgram.Add((methodBase,offset));
				}
			}
			listOfProgram.RemoveAll(x => KnownProgram.IsOfConnection(x.method.DeclaringType!));
			if(listOfProgram.Count==0) {
				return null;
			}
			question.AskedBy=KnownProgram.GetName(listOfProgram[0].method);
			int idxWindow=listOfProgram.FindIndex(x => KnownProgram.GetOrigin(x.method.DeclaringType!.Assembly)==Origin.Window);
			if(idxWindow>=0) {
				question.Window=KnownProgram.GetName(listOfProgram[idxWindow].method);
			}
			List<string> listWay=new List<string>();
			foreach((MethodBase method,int offset) in listOfProgram.Take(idxWindow>=0 ? idxWindow+1 : 12)) {
				string name=KnownProgram.GetName(method);
				if(listWay.LastOrDefault()!=name) {//overloads, a lambda in its method
					listWay.Add(name);
				}
			}
			question.Way=string.Join(" < ",listWay);
			if(idxWindow<0 && isTest) {
				question.Kind=QuestionKind.Test;
				return question;
			}
			question.Kind=idxWindow<0 ? QuestionKind.Thread : isAnythingRead ? QuestionKind.Window : QuestionKind.Direct;
			if(!isAnythingRead) {
				return question;
			}
			SortedSet<string> setAreasOff=new SortedSet<string>(StringComparer.Ordinal);
			foreach((MethodBase method,int offset) in listOfProgram) {
				setAreasOff.UnionWith(RoutingQuestions.GetAreasOff(method,offset));
			}
			if(setAreasOff.Count>0) {
				question.Kind=QuestionKind.AreaOff;
				question.AreasOff=string.Join(", ",setAreasOff);
			}
			return question;
		}
	}
}
