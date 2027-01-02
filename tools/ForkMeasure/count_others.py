#!/usr/bin/env python3
"""Lines of the server and the web app, by the rule of measure_fork.py: a line counts when it has a letter or a digit.

    python tools/ForkMeasure/count_others.py REPOSITORY COMMIT [REPOSITORY COMMIT ...]

Code files only. vendor/ (what a repository brings along from others) is left out. Python 3 and git.
"""
import re
import subprocess
import sys

CODE = ('rs', 'sql', 'py', 'js', 'mjs', 'ts', 'tsx', 'css', 'html', 'sh')
ALNUM = re.compile(rb'[A-Za-z0-9]')
TESTS = re.compile(r'\.test\.|(^|/)tests?/|\.cases\.|/testing/|_tests?\.rs$')


def git(repo, *args, **kw):
	return subprocess.run(['git', '-C', repo, *args], capture_output=True, check=True, **kw).stdout


def files(repo, ref):
	rows = [r.split(b'\t', 1) for r in git(repo, 'ls-tree', '-r', '-z', ref).split(b'\0') if r]
	rows = [(meta.split()[2], path.decode()) for meta, path in rows]
	rows = [(blob, path) for blob, path in rows if path.rsplit('.', 1)[-1] in CODE and not path.startswith('vendor/')]
	out, at = git(repo, 'cat-file', '--batch', input=b'\n'.join(b for b, _ in rows) + b'\n'), 0
	for _, path in rows:
		end = out.index(b'\n', at)
		size = int(out[at:end].split()[2])
		yield path, out[end + 1:end + 1 + size]
		at = end + 2 + size


for repo, ref in zip(sys.argv[1::2], sys.argv[2::2]):
	count, tests, generated, rest = 0, 0, 0, 0
	for path, data in files(repo, ref):
		lines = sum(1 for line in data.split(b'\n') if ALNUM.search(line))
		count += 1
		if TESTS.search(path):
			tests += lines
		elif b'enerated' in data[:300] or '.gen.' in path:
			generated += lines
		else:
			rest += lines
	print(f'{repo} {ref}: {count:,} files, {tests + generated + rest:,} lines: tests {tests:,}, generated {generated:,}, the rest {rest:,}')
