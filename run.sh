#!/bin/bash
# Wrapper para `dotnet fsi`: NuGetAudit precisa ser variavel de ambiente do
# PROCESSO PAI. O `#r "nuget:"` de um .fsx roda o restore antes de qualquer
# codigo nosso executar, entao nao da para suprimir o aviso de dentro do
# proprio script — precisa estar setado antes do `dotnet fsi` nascer. Ver
# CLAUDE.md ("Aviso de auditoria do NuGet").
NuGetAudit=false dotnet fsi "$@"
