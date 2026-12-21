// Unico ponto de #load do projeto. Cada script individual mantem seu
// proprio #load para as dependencias diretas, de forma que abri-lo
// isoladamente no editor tenha contexto completo para o linter. Scripts
// "de jogo" (demos/*.fsx) devem dar #load so neste arquivo — nunca
// #load direto nos modulos abaixo — para nao recriar o diamante de
// dependencias que o fsi nao deduplica entre #load de topo distintos.
#load "engines/Debug.fsx"
#load "engines/Agents.fsx"
#load "engines/SafeAgent.fsx"
#load "tetris/Utils.fsx"
#load "tetris/Types.fsx"
#load "tetris/Constants.fsx"
#load "tetris/Helper.fsx"
#load "tetris/Scoring.fsx"
#load "tetris/Controls.fsx"
#load "tetris/Game.fsx"
#load "views/GnuplotDisplay.fsx"
#load "views/TUI.fsx"
#load "views/SvgKittyDisplay.fsx"
