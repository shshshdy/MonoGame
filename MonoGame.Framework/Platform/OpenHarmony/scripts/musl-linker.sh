#!/usr/bin/env bash
# 供 NativeAOT 在 glibc 主机上链接 linux-musl-arm64 产物使用的链接器包装（传给 -p:CppCompilerAndLinker=）。
# 1) 过滤 ILCompiler 交叉编译时追加的 --target=aarch64-linux-musl（gcc 包装脚本不识别该选项）；
# 2) 追加 __getauxval -> getauxval 兼容对象（glibc 的 libgcc.a(lse-init.o) 引用 __getauxval，而 musl 只导出 getauxval）。
set -euo pipefail

COMPAT_DIR="${MUSL_COMPAT_DIR:-/tmp/ohos-vulkangame-musl-compat}"
mkdir -p "${COMPAT_DIR}"
if [ ! -f "${COMPAT_DIR}/compat.o" ]; then
    printf 'unsigned long getauxval(unsigned long);\nunsigned long __getauxval(unsigned long t){ return getauxval(t); }\n' > "${COMPAT_DIR}/compat.c"
    aarch64-linux-musl-gcc -fPIC -O2 -c "${COMPAT_DIR}/compat.c" -o "${COMPAT_DIR}/compat.o"
fi

out=()
for a in "$@"; do
    case "$a" in
        --target=*) ;;
        *) out+=("$a") ;;
    esac
done

exec aarch64-linux-musl-gcc "${out[@]}" "${COMPAT_DIR}/compat.o"