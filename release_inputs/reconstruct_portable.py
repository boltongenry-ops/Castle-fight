import argparse
from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
from pathlib import Path
import shutil
import struct
import subprocess
from tempfile import TemporaryDirectory
from urllib.request import urlretrieve
from zipfile import ZipFile


def digest(path):
    with path.open('rb') as f:
        return hashlib.file_digest(f, 'sha256').hexdigest()


def verify(path, expected):
    if path.stat().st_size != expected['size'] or digest(path) != expected['sha256']:
        raise ValueError(f'Wrong size or SHA-256 for {path}')


def rebuilt(baseline, root, entries):
    if not entries:
        return []
    downloaded = root / '7z2409-extra.7z'
    urlretrieve('https://github.com/ip7z/7zip/releases/download/24.09/7z2409-extra.7z', downloaded)
    assert digest(downloaded) == '43ae97658d0fc5b4eec4d409d85f7bed74a80945fd5704333a3599e0bd79b5fc'
    system_tool = shutil.which('7z') or r'C:\Program Files\7-Zip\7z.exe'
    subprocess.run([system_tool, 'x', '-y', f'-o{root}', downloaded, r'x64\7za.exe'], check=True, stdout=subprocess.DEVNULL)
    tool = root / 'x64' / '7za.exe'
    def encode(job):
        index, item = job
        name = Path(item['path']).name
        raw = root / name
        with ZipFile(baseline) as archive, archive.open(item['path']) as f, raw.open('wb') as out:
            shutil.copyfileobj(f, out, length=1 << 20)
        assert digest(raw) == item['sha256'], name
        zipped = root / f'{index}.zip'
        subprocess.run([tool, 'a', '-tzip', '-mm=Deflate', '-mx=9', '-mfb=258', '-mpass=3', '-mmt=1', zipped, name], cwd=root, check=True, stdout=subprocess.DEVNULL)
        raw.unlink()
        with ZipFile(zipped) as z:
            info = z.getinfo(name)
            assert info.compress_type == 8 and info.compress_size == item['size'], name
        with zipped.open('rb') as f:
            f.seek(info.header_offset)
            fields = struct.unpack('<IHHHHHIIIHH', f.read(30))
            assert fields[0] == 0x04034b50
            return zipped, f.tell() + fields[-2] + fields[-1]

    with ThreadPoolExecutor(max_workers=4) as pool:
        return list(pool.map(encode, enumerate(entries)))



def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('baseline', type=Path)
    parser.add_argument('patch', type=Path)
    parser.add_argument('recipe', type=Path)
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    recipe = json.loads(args.recipe.read_bytes())
    verify(args.baseline, recipe['old'])
    verify(args.patch, recipe['patch'])
    with TemporaryDirectory(prefix='castle-fight-recompress-') as name, args.output.open('xb') as out:
        recompressed = rebuilt(args.baseline, Path(name), recipe['repacked'])
        streams = {'old': args.baseline.open('rb'), 'patch': args.patch.open('rb')}
        try:
            for kind, at, size in recipe['blocks']:
                if kind == 'repack':
                    path, offset = recompressed[at]
                    with path.open('rb') as source:
                        copy(source, offset, size, out)
                else:
                    copy(streams[kind], at, size, out)
        finally:
            for stream in streams.values():
                stream.close()
    verify(args.output, recipe['windows'])
    print(f'Portable SHA-256 verified: {recipe["windows"]["sha256"]}', flush=True)


def copy(source, offset, size, out):
    source.seek(offset)
    while size:
        data = source.read(min(size, 1 << 20))
        if not data:
            raise ValueError('Truncated package range')
        out.write(data)
        size -= len(data)


if __name__ == '__main__':
    main()
