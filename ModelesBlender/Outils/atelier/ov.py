import duckdb,sys
c=duckdb.connect(); c.execute("INSTALL httpfs;LOAD httpfs;SET s3_region='us-west-2';SET memory_limit='1500MB';SET threads=8")
src="read_parquet('s3://overturemaps-us-west-2/release/2026-12-16.0/theme=places/type=place/*',hive_partitioning=1)"
out=sys.argv[1]
c.execute(f"CREATE TABLE p AS SELECT * FROM {src} WHERE bbox.xmin BETWEEN 10.286 AND 10.320 AND bbox.ymin BETWEEN 36.804 AND 36.838")
print(c.execute("select count(*) from p").fetchone()); print(c.execute("describe p").fetchall())
c.execute(f"COPY (select * exclude(geometry), bbox.xmin lon, bbox.ymin lat from p) TO '{out}/places.json' (FORMAT json, ARRAY true)")
