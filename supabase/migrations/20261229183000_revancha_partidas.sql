ALTER TABLE fourline.partida
    ADD COLUMN decision_posicion_1 TEXT,
    ADD COLUMN decision_posicion_2 TEXT,
    ADD COLUMN id_partida_origen UUID,

    ADD CONSTRAINT partida_decision_1_check
        CHECK (decision_posicion_1 IN (
            'REVANCHA', 'MENU', 'SIGUIENTE'
        )),

    ADD CONSTRAINT partida_decision_2_check
        CHECK (decision_posicion_2 IN (
            'REVANCHA', 'MENU', 'SIGUIENTE'
        )),

    ADD CONSTRAINT partida_origen_fk
        FOREIGN KEY (id_sesion, id_partida_origen)
        REFERENCES fourline.partida(id_sesion, id_partida),

    ADD CONSTRAINT partida_origen_uq
        UNIQUE (id_partida_origen),

    ADD CONSTRAINT partida_origen_check
        CHECK (
            id_partida_origen IS NULL
            OR id_partida_origen <> id_partida
        );
