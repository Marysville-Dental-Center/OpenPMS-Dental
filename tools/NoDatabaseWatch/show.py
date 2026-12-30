#!/usr/bin/env python3
"""Shows the lists of NoDatabaseWatch by window (README.md): python -I show.py <folder> [words of a window or method...]

Rows of kind Window and Thread, each method once for a window, with its tables; the windows that the tests worked with and that asked
nothing any more; then how many rows of the other kinds there are."""
# Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
import collections
import csv
import pathlib
import sys


def main():
    if len(sys.argv) < 2:
        raise SystemExit(__doc__)
    words = [x.lower() for x in sys.argv[2:]]
    windows = collections.defaultdict(lambda: collections.defaultdict(set))
    others = collections.Counter()
    worked = set()
    api = set()
    for path in sorted(pathlib.Path(sys.argv[1]).rglob('*.tsv')):
        with open(path, encoding='utf-8', newline='') as file:
            for row in csv.DictReader(file, delimiter='\t', quoting=csv.QUOTE_NONE):
                place = row['Window'] or '(no window) ' + (row['Way'].split(' < ')[-1] or row['Asked by'])
                if words and not any(x in (place + ' ' + row['Asked by']).lower() for x in words):
                    continue
                if row['Kind'] in ('Window', 'Thread'):
                    windows[place.split('.')[0]][(place, row['Asked by'])].add(row['Tables'])
                elif row['Kind'] == 'Direct':
                    worked.add(place.split('.')[0])
                elif row['Kind'] == 'Api':
                    api.add(place.split('.')[0])
                else:
                    others[row['Kind'] + (' (' + row['Area that is off in the test'] + ')' if row['Area that is off in the test'] else '')] += 1
    for window in sorted(windows, key=lambda x: (-len(windows[x]), x)):
        print(window + ': ' + str(len(windows[window])))
        for (place, asked), tables in sorted(windows[window].items()):
            print('  ' + place.partition('.')[2] + ' < ' + asked + '  [' + '; '.join(sorted(x for x in tables if x)) + ']')
    print('Asked nothing any more, with reading on: ' + (', '.join(sorted(api - set(windows))) or 'none'))
    print('Only seen without reading through the API: ' + (', '.join(sorted(worked - api - set(windows))) or 'none'))
    print(str(sum(len(x) for x in windows.values())) + ' questions of ' + str(len(windows)) + ' windows; besides: ' + (', '.join(f'{x} {n}' for x, n in others.most_common()) or 'none'))


if __name__ == '__main__':
    main()
