#!/bin/bash
set -e

menu() {
    clear
    echo "=========================================="
    echo "   StadiumSystem - Launcher"
    echo "=========================================="
    echo
    echo "  [1] Ejecutar (sin compilar)"
    echo "  [2] Compilar Release + Ejecutar"
    echo "  [3] Solo compilar Release"
    echo "  [4] Salir"
    echo
    read -p "Opcion: " op

    case $op in
        1) run ;;
        2) buildrun ;;
        3) buildonly ;;
        4) end ;;
        *) menu ;;
    esac
}

ensure_docker() {
    if ! docker ps --format '{{.Names}}' | grep -q '^estadio_db$'; then
        echo "Levantando Docker..."
        docker-compose up -d
        sleep 5
    fi

    echo "Aplicando migraciones..."
    dotnet ef database update >/dev/null 2>&1
}

run() {
    ensure_docker
    echo
    echo "Ejecutando..."
    dotnet run --no-build
    echo
    read -p "Detener Docker (s/n): " -n 1 -r detener
    echo
    [[ $detener =~ ^[Ss]$ ]] && docker-compose down
    menu
}

buildrun() {
    ensure_docker
    echo
    echo "Compilando Release..."
    dotnet publish -c Release -o bin/Release/publish --no-restore
    echo
    echo "Ejecutando Release..."
    bin/Release/publish/StadiumSystem
    echo
    read -p "Detener Docker (s/n): " -n 1 -r detener
    echo
    [[ $detener =~ ^[Ss]$ ]] && docker-compose down
    menu
}

buildonly() {
    echo
    echo "Compilando Release..."
    dotnet publish -c Release -o bin/Release/publish --no-restore
    echo
    echo "Release generado en bin/Release/publish/"
    echo
    read -p "Presiona Enter para volver..."
    menu
}

end() {
    echo "Adios."
    exit 0
}

menu
