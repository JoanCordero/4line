Jugador {
    pk id_jugador,
    nombre_usuario,
    fecha_registro
}

Sesion {
    PK id_sesion,
    UQ cod_sesion,
    fecha_creacion,
    estado
}

Participante {
    PK id_participante,
    FK id_jugador,
    FK id_sesion,
    posicion,
    confirmado
}

juego {
    pk id_juego,
    tipo,
    cantidad_jugadores
}

partida {
    pk id_partida,
    fk id_juego,
    fk id_sesion,
    fecha
}

EstadoPartida {
    pk id_estadopartida,
    fk id_partida

}

jugada {
    pk id_jugada,
    fk id_jugador,
    turno
}

resultado {
    id_resultado,
    fk id_juego
}